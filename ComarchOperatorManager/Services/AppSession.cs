using ComarchOperatorManager.Configuration;
using ComarchOperatorManager.Data;
using ComarchOperatorManager.Printing;
using ComarchOperatorManager.Xl;

namespace ComarchOperatorManager.Services;

/// <summary>
/// Everything the application needs once it is connected to Comarch. Built once at
/// start-up from appsettings.json and passed down to the view models.
/// </summary>
public sealed class AppSession : IDisposable
{
    private AppSession(AppSettings settings, ComarchRepository repository, XlSession xl, NewOperatorTarget target)
    {
        Settings = settings;
        Repository = repository;
        Xl = xl;
        Target = target;
        Printing = new PrintService(settings.Label);
        Operators = new OperatorService(repository, xl, target);
    }

    public AppSettings Settings { get; }

    public ComarchRepository Repository { get; }

    public XlSession Xl { get; }

    /// <summary>Position and branch new operators are created in, with names from the database.</summary>
    public NewOperatorTarget Target { get; }

    public PrintService Printing { get; }

    public OperatorService Operators { get; }

    public string ConnectionCaption =>
        $"{Settings.Comarch.Database} · {Repository.Server}\\{Repository.Database} · {Xl.Operator}";

    /// <summary>Connects to SQL and logs on to XL-API using the configured account.</summary>
    public static async Task<AppSession> StartAsync(AppSettings settings)
    {
        var repository = new ComarchRepository(settings);
        var target = await ResolveTargetAsync(repository, settings.NewOperator).ConfigureAwait(false);
        var xl = await XlSession.LogOnAsync(settings.Comarch).ConfigureAwait(false);

        return new AppSession(settings, repository, xl, target);
    }

    private static async Task<NewOperatorTarget> ResolveTargetAsync(
        ComarchRepository repository, NewOperatorSettings settings)
    {
        var (position, branch) = await repository
            .GetTargetNamesAsync(settings.PositionId, settings.BranchId)
            .ConfigureAwait(false);

        if (position is null)
            throw new InvalidOperationException(
                $"W bazie nie ma stanowiska o identyfikatorze {settings.PositionId}. " +
                "Popraw \"NewOperator:PositionId\" w appsettings.json.");

        if (branch is null)
            throw new InvalidOperationException(
                $"W bazie nie ma centrum o identyfikatorze {settings.BranchId}. " +
                "Popraw \"NewOperator:BranchId\" w appsettings.json.");

        return new NewOperatorTarget(settings.PositionId, settings.BranchId, position, branch);
    }

    public void Dispose() => Xl.Dispose();
}
