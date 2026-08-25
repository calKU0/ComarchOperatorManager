using ComarchOperatorManager.Xl;

namespace ComarchOperatorManager.Model;

/// <summary>
/// An employee card from CDN.PrcKarty. Archived cards are filtered out in SQL, so
/// everything the application sees is current.
/// </summary>
public sealed class Employee
{
    public required Gid Gid { get; init; }

    public required string Acronym { get; init; }

    public required string FirstName { get; init; }

    public required string LastName { get; init; }

    public string? Email { get; init; }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public string Caption => string.IsNullOrWhiteSpace(Acronym) ? FullName : $"{FullName} ({Acronym})";
}
