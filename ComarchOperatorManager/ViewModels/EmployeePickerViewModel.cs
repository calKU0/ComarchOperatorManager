using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ComarchOperatorManager.Model;
using ComarchOperatorManager.Services;

namespace ComarchOperatorManager.ViewModels;

public sealed partial class EmployeePickerViewModel : ObservableObject
{
    private readonly AppSession _session;
    private CancellationTokenSource? _search;

    public EmployeePickerViewModel(AppSession session, string initialPhrase)
    {
        _session = session;
        _phrase = initialPhrase;
        ScheduleSearch();
    }

    public ObservableCollection<Employee> Results { get; } = [];

    public event EventHandler? Confirmed;

    [ObservableProperty]
    private string _phrase;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private Employee? _selected;

    [ObservableProperty]
    private bool _busy;

    [ObservableProperty]
    private string _status = string.Empty;

    public bool CanConfirm => Selected is not null;

    partial void OnPhraseChanged(string value) => ScheduleSearch();

    private void ScheduleSearch()
    {
        _search?.Cancel();
        _search = new CancellationTokenSource();
        _ = SearchAsync(_search.Token);
    }

    private async Task SearchAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(250, token).ConfigureAwait(true);

            Busy = true;
            var found = await _session.Repository
                .SearchEmployeesAsync(Phrase, token: token)
                .ConfigureAwait(true);

            if (token.IsCancellationRequested)
                return;

            Results.Clear();
            foreach (var employee in found)
                Results.Add(employee);

            Status = Results.Count == 0
                ? "Brak pracowników pasujących do wyszukiwania."
                : $"Znaleziono: {Results.Count}";
        }
        catch (OperationCanceledException)
        {
            // the user is still typing
        }
        catch (Exception ex)
        {
            Status = $"Błąd wyszukiwania: {ex.Message}";
        }
        finally
        {
            if (!token.IsCancellationRequested)
                Busy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private void Confirm() => Confirmed?.Invoke(this, EventArgs.Empty);
}
