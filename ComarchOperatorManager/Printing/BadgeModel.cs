using System.Windows.Media;
using ComarchOperatorManager.Model;

namespace ComarchOperatorManager.Printing;

/// <summary>Content of a single badge label, together with its measurements.</summary>
public sealed class BadgeModel
{
    public required string Acronym { get; init; }

    public required string FullName { get; init; }

    public required ImageSource Qr { get; init; }

    public required BadgeLayout Layout { get; init; }

    /// <summary>
    /// Builds the badge for an operator. The QR carries the employee e-mail and Ope_Haslo
    /// verbatim - the SHA-256 string Comarch stores - so nothing has to know the plain password.
    /// </summary>
    public static BadgeModel Create(XlOperator operatorCard, BadgeLayout layout) => new()
    {
        Acronym = operatorCard.Acronym.ToUpperInvariant(),
        FullName = operatorCard.FullName,
        Layout = layout,
        Qr = QrGenerator.Create(QrGenerator.BuildPayload(
            operatorCard.EmployeeEmail ?? string.Empty,
            operatorCard.PasswordHash ?? string.Empty)),
    };
}
