namespace ComarchOperatorManager.Model;

/// <summary>Data entered by the user on the new-operator form.</summary>
public sealed class NewOperatorRequest
{
    public required string Acronym { get; init; }

    public required string FirstName { get; init; }

    public required string LastName { get; init; }

    public required string Password { get; init; }

    /// <summary>
    /// Address stored on the employee card (Prc_EMail). It also becomes the first field of
    /// the badge QR code, so it is always required.
    /// </summary>
    public required string Email { get; init; }

    /// <summary>Employee picked by hand. When null the application looks one up by name.</summary>
    public Employee? SelectedEmployee { get; init; }

    public string FullName => $"{FirstName} {LastName}".Trim();
}
