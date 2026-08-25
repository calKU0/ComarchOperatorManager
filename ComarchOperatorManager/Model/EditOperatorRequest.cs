using ComarchOperatorManager.Xl;

namespace ComarchOperatorManager.Model;

/// <summary>
/// Changes the user asked for on an existing operator. Only the fields that actually differ
/// from the card are written, so an untouched form performs no updates at all.
/// </summary>
public sealed class EditOperatorRequest
{
    public required Gid Gid { get; init; }

    public required string Acronym { get; init; }

    /// <summary>Empty means "leave the current password alone".</summary>
    public string? Password { get; init; }

    /// <summary>Address for the linked employee card. Ignored when no employee is linked.</summary>
    public string? Email { get; init; }

    /// <summary>Employee the operator should point at. Null leaves the current link alone.</summary>
    public Employee? Employee { get; init; }
}
