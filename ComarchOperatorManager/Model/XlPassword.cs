using System.Security.Cryptography;
using System.Text;

namespace ComarchOperatorManager.Model;

/// <summary>Rules for the operator password accepted by Comarch ERP XL.</summary>
public static class XlPassword
{
    /// <summary>Longest password accepted by XLZmienHaslo (CSTRING(17)).</summary>
    public const int MaxLength = 16;

    /// <summary>
    /// XL is a native application working on ANSI bytes, so the password is limited to
    /// printable ASCII without spaces. That also keeps it typable on a warehouse terminal.
    /// </summary>
    public static bool IsAllowed(string password) =>
        password.All(c => c is > (char)32 and < (char)127);

    /// <summary>
    /// The value Comarch keeps in CDN.OpeKarty.Ope_Haslo: unsalted SHA-256 of the password,
    /// written as upper-case hexadecimal. Needed when changing the password of an operator
    /// whose current password nobody knows - XLZmienHaslo insists on the old one.
    /// </summary>
    public static string Hash(string password) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(password)));
}
