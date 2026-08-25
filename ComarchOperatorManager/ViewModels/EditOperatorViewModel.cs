using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Services;
using ComarchOperatorManager.Views;

namespace ComarchOperatorManager.ViewModels;

public sealed partial class EditOperatorViewModel : ObservableObject
{
    private readonly AppSession _session;
    private readonly XlOperator _operator;

    public EditOperatorViewModel(AppSession session, XlOperator operatorCard)
    {
        _session = session;
        _operator = operatorCard;

        _acronym = operatorCard.Acronym;
        _email = operatorCard.EmployeeEmail ?? string.Empty;
        _isArchived = operatorCard.IsArchived;

        if (operatorCard.HasEmployee)
            _ = LoadEmployeeAsync();
        else
            EmployeeStatus = "Operator nie jest powiązany z żadnym pracownikiem.";
    }

    /// <summary>Filled in after a successful save; null when the window was closed or archived.</summary>
    public OperatorResult? Result { get; private set; }

    /// <summary>Set when the window was closed by archiving or restoring, not by saving.</summary>
    public bool ArchivingChanged { get; private set; }

    public event EventHandler? Finished;

    public string FullName => _operator.FullName;

    public string OperatorCaption =>
        string.Join(" · ", new[] { _operator.Position, _operator.Branch }
            .Where(t => !string.IsNullOrWhiteSpace(t)));

    public int MaxPasswordLength => XlPassword.MaxLength;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    private string _acronym;

    /// <summary>Empty means the current password stays as it is.</summary>
    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _email;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditEmail))]
    private Employee? _employee;

    [ObservableProperty]
    private string _employeeStatus = "Wczytywanie karty pracownika...";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArchiveButtonText))]
    [NotifyPropertyChangedFor(nameof(ArchiveNotice))]
    private bool _isArchived;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(ToggleArchiveCommand))]
    private bool _busy;

    /// <summary>The address lives on the employee card, so without one there is nowhere to put it.</summary>
    public bool CanEditEmail => Employee is not null;

    public bool CanSave => !Busy && Acronym.Trim().Length > 0;

    public bool CanToggleArchive => !Busy;

    public string ArchiveButtonText => IsArchived ? "Przywróć z archiwum" : "Zarchiwizuj operatora";

    public string? ArchiveNotice => IsArchived
        ? "Ten operator jest zarchiwizowany - jego konto jest zablokowane w Comarchu."
        : null;

    private async Task LoadEmployeeAsync()
    {
        try
        {
            Employee = await _session.Repository
                .GetEmployeeAsync(_operator.EmployeeGid!.Value)
                .ConfigureAwait(true);

            EmployeeStatus = Employee is null
                ? "Nie udało się wczytać powiązanej karty pracownika."
                : $"Powiązany pracownik: {Employee.Caption}.";
        }
        catch (Exception ex)
        {
            EmployeeStatus = $"Błąd odczytu karty pracownika: {ex.Message}";
        }
    }

    [RelayCommand]
    private void PickEmployee()
    {
        var model = new EmployeePickerViewModel(_session, Employee?.LastName ?? _operator.FullName);
        var window = new EmployeePickerWindow(model)
        {
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive),
        };

        if (window.ShowDialog() != true || model.Selected is not { } picked)
            return;

        Employee = picked;
        EmployeeStatus = $"Nowy pracownik: {picked.Caption}.";

        // The address always belongs to the card it is stored on.
        if (!string.IsNullOrWhiteSpace(picked.Email))
            Email = picked.Email.Trim();
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        Error = Validate();
        if (Error is not null)
            return;

        Busy = true;
        try
        {
            var request = new EditOperatorRequest
            {
                Gid = _operator.Gid,
                Acronym = Acronym.Trim().ToUpperInvariant(),
                Password = Password.Length == 0 ? null : Password,
                Email = CanEditEmail ? Email.Trim() : null,
                Employee = Employee,
            };

            Result = await _session.Operators.UpdateAsync(_operator, request).ConfigureAwait(true);
            Finished?.Invoke(this, EventArgs.Empty);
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

    [RelayCommand(CanExecute = nameof(CanToggleArchive))]
    private async Task ToggleArchiveAsync()
    {
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);
        var archiving = !IsArchived;

        var confirmed = archiving
            ? MessageWindow.Confirm(owner,
                $"Zarchiwizować operatora {_operator.Acronym}?",
                "Konto zostanie zablokowane w Comarchu i zniknie z listy - zobaczysz je po zaznaczeniu " +
                "\"Pokaż zarchiwizowanych\". Operatora można później przywrócić.",
                "Zarchiwizuj")
            : MessageWindow.Confirm(owner,
                $"Przywrócić operatora {_operator.Acronym}?",
                "Konto zostanie odblokowane w Comarchu i wróci na listę.",
                "Przywróć");

        if (!confirmed)
            return;

        Busy = true;
        try
        {
            await _session.Operators.SetArchivedAsync(_operator.Gid, archiving).ConfigureAwait(true);
            IsArchived = archiving;
            ArchivingChanged = true;
            Finished?.Invoke(this, EventArgs.Empty);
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

        if (Password.Length > 0)
        {
            if (Password.Length > XlPassword.MaxLength)
                return $"Hasło może mieć najwyżej {XlPassword.MaxLength} znaków.";

            if (!XlPassword.IsAllowed(Password))
                return "Hasło może zawierać wyłącznie znaki ASCII bez spacji.";
        }

        if (CanEditEmail)
        {
            var email = Email.Trim();

            if (email.Length == 0)
                return "Adres e-mail jest wymagany - trafia do kodu QR na identyfikatorze.";

            if (email.Any(char.IsWhiteSpace) || email.Count(c => c == '@') != 1 ||
                email.StartsWith('@') || email.EndsWith('@') || !email.Contains('.'))
            {
                return "Podany adres e-mail jest nieprawidłowy.";
            }
        }

        return null;
    }
}
