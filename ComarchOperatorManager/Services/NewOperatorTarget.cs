namespace ComarchOperatorManager.Services;

/// <summary>
/// Where new operators land, with the names resolved from the database so the interface
/// never has to show raw Comarch identifiers.
/// </summary>
public sealed record NewOperatorTarget(int PositionId, int BranchId, string PositionName, string BranchName)
{
    public string Caption => $"{PositionName} · {BranchName}";
}
