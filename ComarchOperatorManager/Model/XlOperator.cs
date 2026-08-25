using ComarchOperatorManager.Xl;

namespace ComarchOperatorManager.Model;

/// <summary>An operator from CDN.OpeKarty together with the employee it points at.</summary>
public sealed class XlOperator
{
    public required Gid Gid { get; init; }

    public required string Acronym { get; init; }

    /// <summary>Ope_Nazwisko - Comarch keeps "First Last" in this single column.</summary>
    public required string FullName { get; init; }

    /// <summary>Ope_StaNumer - position identifier, e.g. 8 for "Magazynierzy".</summary>
    public int PositionId { get; init; }

    public string? Position { get; init; }

    public string? Branch { get; init; }
    public int BranchId { get; init; }

    /// <summary>Ope_Zablokowane = 1 - the flag standing in for an archived operator.</summary>
    public bool IsArchived { get; init; }

    /// <summary>
    /// Ope_Haslo as stored by Comarch: SHA-256 of the password, upper-case hex. This exact
    /// string is what goes into the badge QR code.
    /// </summary>
    public string? PasswordHash { get; init; }

    public Gid? EmployeeGid { get; init; }

    public string? EmployeeAcronym { get; init; }

    public string? EmployeeFullName { get; init; }

    public string? EmployeeEmail { get; init; }

    public bool HasEmployee => EmployeeGid is { Number: not 0 };
}
