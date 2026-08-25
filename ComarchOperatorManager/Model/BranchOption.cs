namespace ComarchOperatorManager.Model;

/// <summary>One entry of the branch filter on the operator list.</summary>
public sealed record BranchOption(int Id, string Name)
{
    /// <summary>Sentinel for "no filter". FRS_ID is never negative, so -1 cannot collide.</summary>
    public static BranchOption All { get; } = new(-1, "Wszystkie centra");

    /// <summary>Operators whose Ope_FrSId points nowhere land here (FRS_ID resolves to 0).</summary>
    public const string NoBranchName = "(bez centrum)";

    /// <summary>
    /// The dropdown renders items through a ContentPresenter, so the text it shows comes from
    /// here. A record would otherwise print its whole shape, ids and all.
    /// </summary>
    public override string ToString() => Name;
}
