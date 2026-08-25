using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Services;
using ComarchOperatorManager.Views;

namespace ComarchOperatorManager.ViewModels;

public sealed partial class NewOperatorViewModel(AppSession session) : ObservableObject
{
    private CancellationTokenSource? _lookup;

    /// <summary>Set once the user types an address of their own - stops following the acronym.</summary>
    private bool _emailIsCustom;

    /// <summary>Guards the auto-fill write so it is not mistaken for a user edit.</summary>
    private bool _fillingEmail;

    /// <summary>Filled in after a successful save.</summary>
    public OperatorResult? Result { get; private set; }

    public event EventHandler? Saved;

    public int MaxPasswordLength => XlPassword.MaxLength;

    public string TargetCaption => session.Target.Caption;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _acronym = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _firstName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _lastName = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _password = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _email = string.Empty;

    [ObservableProperty]
    private Employee? _matchedEmployee;

    [ObservableProperty]
    private string _employeeStatus = "Podaj imię i nazwisko - pracownik zostanie odszukany automatycznie.";

    [ObservableProperty]
    private bool _employeePickedByHand;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private bool _busy;

    public bool CanSave =>
        !Busy &&
        Acronym.Trim().Length > 0 &&
        FirstName.Trim().Length > 0 &&
        LastName.Trim().Length > 0 &&
        Password.Length > 0 &&
        Email.Trim().Length > 0;

    partial void OnFirstNameChanged(string value) => ScheduleLookup();

    partial void OnLastNameChanged(string value) => ScheduleLookup();

    // ---------------------------------------------------------- e-mail

    partial void OnAcronymChanged(string value)
    {
        if (_emailIsCustom)
            return;

        _fillingEmail = true;
        Email = DefaultEmailFor(value);
        _fillingEmail = false;
    }

    partial void OnEmailChanged(string value)
    {
        if (_fillingEmail)
            return;

        // Clearing the field hands control back to the acronym; anything else is the
        // user's own address and must survive later acronym edits.
        _emailIsCustom = value.Trim().Length > 0 &&
                         !string.Equals(value.Trim(), DefaultEmailFor(Acronym), StringComparison.OrdinalIgnoreCase);
    }

    private string DefaultEmailFor(string acronym)
    {
        var local = acronym.Trim().ToLowerInvariant();
        return local.Length == 0 ? string.Empty : $"{local}@{session.Settings.NewOperator.EmailDomain}";
    }

    // ---------------------------------------------------------- employee lookup

    private void ScheduleLookup()
    {
        if (EmployeePickedByHand)
            return;

        _lookup?.Cancel();
        _lookup = new CancellationTokenSource();
        _ = LookUpEmployeeAsync(_lookup.Token);
    }

    private async Task LookUpEmployeeAsync(CancellationToken token)
    {
        var firstName = FirstName.Trim();
        var lastName = LastName.Trim();

        if (firstName.Length == 0 || lastName.Length == 0)
        {
            MatchedEmployee = null;
            EmployeeStatus = "Podaj imię i nazwisko - pracownik zostanie odszukany automatycznie.";
            return;
        }

        try
        {
            await Task.Delay(350, token).ConfigureAwait(true);

            var candidates = await session.Repository
                .FindEmployeesByNameAsync(firstName, lastName, token)
                .ConfigureAwait(true);

            if (token.IsCancellationRequested)
                return;

            switch (candidates.Count)
            {
                case 0:
                    MatchedEmployee = null;
                    EmployeeStatus =
                        $"Nie znaleziono pracownika \"{firstName} {lastName}\". Bez karty pracownika nie ma gdzie " +
                        "zapisać adresu e-mail, a bez adresu kod QR będzie niepełny - wskaż kartę ręcznie.";
                    break;

                case 1:
                    MatchedEmployee = candidates[0];
                    EmployeeStatus = $"Znaleziono pracownika {candidates[0].Caption}.";
                    break;

                default:
                    MatchedEmployee = null;
                    EmployeeStatus =
                        $"Pasuje {candidates.Count} kart pracownika " +
                        $"({string.Join(", ", candidates.Select(e => e.Acronym))}) - wskaż właściwą ręcznie.";
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // the user is still typing - this result is stale
        }
        catch (Exception ex)
        {
            MatchedEmployee = null;
            EmployeeStatus = $"Błąd wyszukiwania pracownika: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PickEmployee()
    {
        var model = new EmployeePickerViewModel(session, $"{FirstName} {LastName}".Trim());
        var window = new EmployeePickerWindow(model)
        {
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
        };

        if (window.ShowDialog() != true || model.Selected is not { } employee)
            return;

        ApplyPickedEmployee(employee);
    }

    /// <summary>
    /// Copies the card the user pointed at into the form. The name and the address on the
    /// card are what Comarch already knows, so they win over anything typed so far.
    /// </summary>
    public void ApplyPickedEmployee(Employee employee)
    {
        _lookup?.Cancel();
        MatchedEmployee = employee;
        EmployeePickedByHand = true;

        FirstName = employee.FirstName;
        LastName = employee.LastName;

        if (!string.IsNullOrWhiteSpace(employee.Email))
        {
            _fillingEmail = true;
            Email = employee.Email.Trim();
            _fillingEmail = false;

            // A real address from the card outranks the one generated from the acronym.
            _emailIsCustom = true;
        }

        EmployeeStatus = $"Wskazano ręcznie: {employee.Caption}.";
    }

    [RelayCommand]
    private void ResumeAutoLookup()
    {
        EmployeePickedByHand = false;
        ScheduleLookup();
    }

    // ---------------------------------------------------------- save

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        Error = Validate();
        if (Error is not null)
            return;

        Busy = true;
        try
        {
            var request = new NewOperatorRequest
            {
                Acronym = Acronym.Trim().ToUpperInvariant(),
                FirstName = FirstName.Trim(),
                LastName = LastName.Trim(),
                Password = Password,
                Email = Email.Trim(),
                SelectedEmployee = MatchedEmployee,
            };

            Result = await session.Operators.CreateAsync(request).ConfigureAwait(true);
            Saved?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Error = ex.Message;
        }
        finally
        {
            Busy = false;
        }
    }

    private string? Validate()
    {
        var acronym = Acronym.Trim();

        if (acronym.Length is 0 or > 8)
            return "Akronim operatora musi mieć od 1 do 8 znaków.";

        if (acronym.Any(char.IsWhiteSpace))
            return "Akronim nie może zawierać spacji.";

        if ($"{FirstName.Trim()} {LastName.Trim()}".Length > 30)
            return "Imię i nazwisko razem nie mogą przekroczyć 30 znaków - tyle mieści pole operatora w Comarchu.";

        if (Password.Length > XlPassword.MaxLength)
            return $"Hasło może mieć najwyżej {XlPassword.MaxLength} znaków.";

        if (!XlPassword.IsAllowed(Password))
            return "Hasło może zawierać wyłącznie znaki ASCII bez spacji.";

        var email = Email.Trim();

        if (email.Length == 0)
            return "Adres e-mail jest wymagany - trafia do kodu QR na identyfikatorze.";

        if (email.Any(char.IsWhiteSpace) || email.Count(c => c == '@') != 1 ||
            email.StartsWith('@') || email.EndsWith('@') || !email.Contains('.'))
        {
            return "Podany adres e-mail jest nieprawidłowy.";
        }

        if (MatchedEmployee is null)
            return "Adres e-mail zapisujemy na karcie pracownika - wskaż pracownika, do którego należy operator.";

        return null;
    }
}
