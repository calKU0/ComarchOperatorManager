using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Services;
using ComarchOperatorManager.Views;

namespace ComarchOperatorManager.ViewModels;

public sealed partial class MainViewModel(AppSession session) : ObservableObject
{
    private IReadOnlyList<XlOperator> _allOperators = [];

    public ObservableCollection<XlOperator> Operators { get; } = [];

    /// <summary>Branches the loaded operators actually belong to, plus an "all" entry.</summary>
    public ObservableCollection<BranchOption> Branches { get; } = [];

    public string ConnectionCaption => session.ConnectionCaption;

    public string LabelCaption =>
        $"Etykieta {session.Printing.WidthMm:0.#} × {session.Printing.HeightMm:0.#} mm";

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    private BranchOption? _selectedBranch;

    [ObservableProperty]
    private bool _showArchived;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    private XlOperator? _selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    [NotifyCanExecuteChangedFor(nameof(NewOperatorCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrintCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand))]
    private bool _busy;

    [ObservableProperty]
    private string _status = "Wczytywanie...";

    public bool IsIdle => !Busy;

    public bool CanPrint => !Busy && Selected is not null;

    public bool CanEdit => !Busy && Selected is not null;

    partial void OnFilterChanged(string value) => ApplyFilter();

    partial void OnSelectedBranchChanged(BranchOption? value) => ApplyFilter();

    partial void OnShowArchivedChanged(bool value) => ApplyFilter();

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task RefreshAsync()
    {
        Busy = true;
        Status = "Wczytywanie operatorów...";
        try
        {
            _allOperators = await session.Repository.GetOperatorsAsync().ConfigureAwait(true);
            RebuildBranches();
            ApplyFilter();
        }
        catch (Exception ex)
        {
            Status = "Nie udało się wczytać listy operatorów.";
            MessageWindow.ShowError(Application.Current?.MainWindow, "Błąd odczytu z bazy", ex);
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task NewOperatorAsync()
    {
        var model = new NewOperatorViewModel(session);
        var window = new NewOperatorWindow(model) { Owner = Application.Current?.MainWindow };

        if (window.ShowDialog() != true || model.Result is not { } result)
            return;

        await RefreshAsync().ConfigureAwait(true);
        Select(result.Acronym);

        MessageWindow.Show(
            Application.Current?.MainWindow,
            result.IsClean ? MessageKind.Success : MessageKind.Warning,
            result.IsClean
                ? $"Operator {result.Acronym} został założony"
                : $"Operator {result.Acronym} założony z zastrzeżeniami",
            bullets: result.Steps.Concat(result.Warnings));

        OpenPrintWindow(result.Acronym);
    }

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task EditAsync()
    {
        if (Selected is not { } operatorCard)
            return;

        var model = new EditOperatorViewModel(session, operatorCard);
        var window = new EditOperatorWindow(model) { Owner = Application.Current?.MainWindow };

        if (window.ShowDialog() != true)
            return;

        await RefreshAsync().ConfigureAwait(true);

        if (model.ArchivingChanged)
        {
            var archived = model.IsArchived;

            // A freshly archived operator is only visible with the checkbox on - say so
            // rather than letting him quietly vanish from the list.
            if (archived && !ShowArchived)
                Status = $"Operator {operatorCard.Acronym} zarchiwizowany - zaznacz \"Pokaż zarchiwizowanych\", aby go zobaczyć.";
            else
                Select(operatorCard.Acronym);

            MessageWindow.Show(Application.Current?.MainWindow, MessageKind.Success,
                archived
                    ? $"Operator {operatorCard.Acronym} został zarchiwizowany"
                    : $"Operator {operatorCard.Acronym} wrócił z archiwum",
                archived
                    ? "Konto jest zablokowane w Comarchu i nie pojawia się na liście."
                    : "Konto jest odblokowane i znów widać je na liście.");
            return;
        }

        if (model.Result is not { } result)
            return;

        Select(result.Acronym);

        if (result.DidNothing)
        {
            Status = $"Operator {result.Acronym}: nic nie wymagało zmiany.";
            return;
        }

        MessageWindow.Show(
            Application.Current?.MainWindow,
            result.IsClean ? MessageKind.Success : MessageKind.Warning,
            result.IsClean
                ? $"Zapisano zmiany operatora {result.Acronym}"
                : $"Operator {result.Acronym} zapisany z zastrzeżeniami",
            bullets: result.Steps.Concat(result.Warnings));
    }

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private void Print()
    {
        if (Selected is { } operatorCard)
            OpenPrintWindow(operatorCard.Acronym);
    }

    private void OpenPrintWindow(string acronym)
    {
        var operatorCard = _allOperators.FirstOrDefault(o =>
            string.Equals(o.Acronym, acronym, StringComparison.OrdinalIgnoreCase));

        if (operatorCard is null)
        {
            MessageWindow.Show(Application.Current?.MainWindow, MessageKind.Warning,
                "Nie znaleziono operatora", $"Operator {acronym} nie jest widoczny na liście.");
            return;
        }

        var model = new PrintViewModel(session, operatorCard);
        new PrintWindow(model) { Owner = Application.Current?.MainWindow }.ShowDialog();
    }

    private void Select(string acronym)
        => Selected = Operators.FirstOrDefault(o =>
            string.Equals(o.Acronym, acronym, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The list of branches follows the data, so it never offers a branch with nobody in it.
    /// Archived operators count too - otherwise ticking the checkbox could make the branch
    /// currently selected disappear from the dropdown.
    /// </summary>
    private void RebuildBranches()
    {
        var previous = SelectedBranch?.Id ?? session.Target.BranchId;

        var options = _allOperators
            .Select(o => new BranchOption(o.BranchId, o.Branch ?? BranchOption.NoBranchName))
            .DistinctBy(b => b.Id)
            .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        // The branch new operators go to must always be selectable, even when it is empty.
        if (options.All(b => b.Id != session.Target.BranchId))
            options.Insert(0, new BranchOption(session.Target.BranchId, session.Target.BranchName));

        Branches.Clear();
        Branches.Add(BranchOption.All);
        foreach (var option in options)
            Branches.Add(option);

        SelectedBranch = Branches.FirstOrDefault(b => b.Id == previous) ?? Branches[0];
    }

    private void ApplyFilter()
    {
        var previouslySelected = Selected?.Acronym;
        var phrase = Filter.Trim();
        var branchId = SelectedBranch?.Id ?? BranchOption.All.Id;

        var visible = _allOperators.Where(o =>
            (branchId == BranchOption.All.Id || o.BranchId == branchId) &&
            (ShowArchived || !o.IsArchived) &&
            Matches(o, phrase));

        Operators.Clear();
        foreach (var operatorCard in visible)
            Operators.Add(operatorCard);

        if (previouslySelected is not null)
            Select(previouslySelected);

        var archived = Operators.Count(o => o.IsArchived);
        Status = archived > 0
            ? $"Widoczni: {Operators.Count} z {_allOperators.Count} (w tym {archived} zarchiwizowanych)"
            : $"Widoczni: {Operators.Count} z {_allOperators.Count}";
    }

    private static bool Matches(XlOperator operatorCard, string phrase)
    {
        if (phrase.Length == 0)
            return true;

        return Contains(operatorCard.Acronym, phrase)
            || Contains(operatorCard.FullName, phrase)
            || Contains(operatorCard.EmployeeAcronym, phrase)
            || Contains(operatorCard.EmployeeFullName, phrase)
            || Contains(operatorCard.EmployeeEmail, phrase);

        static bool Contains(string? text, string phrase)
            => text is not null && text.Contains(phrase, StringComparison.CurrentCultureIgnoreCase);
    }
}
