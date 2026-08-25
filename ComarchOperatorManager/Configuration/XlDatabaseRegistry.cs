using Microsoft.Win32;

namespace ComarchOperatorManager.Configuration;

/// <summary>
/// Reads the Comarch registry mapping of a database alias (e.g. "TESTOWA_2014") onto the
/// SQL server and the physical database name. Thanks to that the application configuration
/// only needs the alias - exactly like logging on through XL-API.
/// </summary>
public static class XlDatabaseRegistry
{
    private const string KeyPath = @"SOFTWARE\CDN\CDNXL\MSSQL\Bazy";

    public readonly record struct DatabaseEntry(string Alias, string Server, string DatabaseName);

    public static DatabaseEntry? Find(string alias)
    {
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = machine.OpenSubKey(KeyPath);
            if (key?.GetValue(alias) is not string value)
                continue;

            if (Parse(alias, value) is { } entry)
                return entry;
        }

        return null;
    }

    /// <summary>Registry value format: "NET:CDNXL_TESTOWA_2014,192.168.0.105,NT=0".</summary>
    private static DatabaseEntry? Parse(string alias, string value)
    {
        var colon = value.IndexOf(':');
        if (colon >= 0)
            value = value[(colon + 1)..];

        var parts = value.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length < 2 || parts[0].Length == 0 || parts[1].Length == 0)
            return null;

        return new DatabaseEntry(alias, Server: parts[1], DatabaseName: parts[0]);
    }
}
