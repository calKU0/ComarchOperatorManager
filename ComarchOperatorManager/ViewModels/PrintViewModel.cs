using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Printing;
using ComarchOperatorManager.Services;

namespace ComarchOperatorManager.ViewModels;

/// <summary>
/// Badge printing. The QR code carries the employee e-mail and Ope_Haslo straight from the
/// database, so nothing has to be typed in - the dialog is just printer, copies and a preview.
/// </summary>
public sealed partial class PrintViewModel : ObservableObject
{
    private readonly AppSession _session;
    private readonly XlOperator _operator;

    public PrintViewModel(AppSession session, XlOperator operatorCard)
    {
        _session = session;
        _operator = operatorCard;

        Printers = PrintService.GetPrinters();
        _selectedPrinter = PrintService.GetDefaultPrinter() is { } preferred && Printers.Contains(preferred)
            ? preferred
            : Printers.FirstOrDefault();

        if (MissingData() is { } problem)
            Error = problem;
        else
            Badge = session.Printing.CreateBadge(operatorCard);
    }

    public string Acronym => _operator.Acronym;

    public string FullName => _operator.FullName;

    public string OperatorCaption =>
        string.Join(" · ", new[] { _operator.Position, _operator.Branch, _operator.EmployeeFullName }
            .Where(t => !string.IsNullOrWhiteSpace(t)));

    public string LabelCaption =>
        $"{_session.Printing.WidthMm:0.#} × {_session.Printing.HeightMm:0.#} mm";

    public IReadOnlyList<string> Printers { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    private string? _selectedPrinter;

    [ObservableProperty]
    private int _copies = 1;

    [ObservableProperty]
    private BadgeModel? _badge;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    private bool _busy;

    [ObservableProperty]
    private string? _info;

    public bool CanPrint =>
        !Busy &&
        Badge is not null &&
        !string.IsNullOrWhiteSpace(SelectedPrinter);

    /// <summary>Both halves of the QR payload come from the database - check they are there.</summary>
    private string? MissingData()
    {
        if (string.IsNullOrWhiteSpace(_operator.EmployeeEmail))
        {
            return _operator.HasEmployee
                ? "Karta pracownika powiązana z operatorem nie ma adresu e-mail - kod QR byłby niepełny."
                : "Operator nie jest powiązany z pracownikiem, więc nie ma adresu e-mail do kodu QR.";
        }

        if (string.IsNullOrWhiteSpace(_operator.PasswordHash))
            return "Operator nie ma hasła zapisanego w Comarchu - identyfikator byłby nieczytelny dla magazynu.";

        return null;
    }

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private void Print()
    {
        Error = null;
        Info = null;
        Busy = true;

        try
        {
            var copies = Math.Max(1, Copies);
            _session.Printing.Print(Badge!, SelectedPrinter!, copies);

            Info = copies > 1
                ? $"Wysłano {copies} etykiety na drukarkę {SelectedPrinter}."
                : $"Wysłano etykietę na drukarkę {SelectedPrinter}.";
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
}
