using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ComarchOperatorManager.Configuration;

/// <summary>Settings loaded from appsettings.json placed next to the executable.</summary>
public sealed class AppSettings
{
    public ComarchSettings Comarch { get; init; } = new();

    public SqlSettings Sql { get; init; } = new();

    public NewOperatorSettings NewOperator { get; init; } = new();

    public LabelSettings Label { get; init; } = new();

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    public static AppSettings Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"Brak pliku konfiguracyjnego: {path}");

        var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options)
                       ?? throw new InvalidDataException($"Plik {path} jest pusty lub nieprawidłowy.");

        settings.Validate(path);
        return settings;
    }

    private void Validate(string path)
    {
        if (string.IsNullOrWhiteSpace(Comarch.Database))
            throw new InvalidDataException($"W pliku {path} brakuje ustawienia \"Comarch:Database\".");

        if (string.IsNullOrWhiteSpace(Comarch.Operator))
            throw new InvalidDataException($"W pliku {path} brakuje ustawienia \"Comarch:Operator\".");
    }
}

public sealed class ComarchSettings
{
    /// <summary>Database alias registered in Comarch ERP XL, e.g. "TESTOWA_2014".</summary>
    public string Database { get; init; } = "TESTOWA_2014";

    /// <summary>
    /// Optional override of the Comarch ERP XL installation folder. Leave it empty - the
    /// folder is discovered from the registry, so an XL upgrade does not break the settings.
    /// </summary>
    public string? XlPath { get; init; }

    /// <summary>XL-API version number - must match the referenced cdn_apiXXXXX.net.dll.</summary>
    public int ApiVersion { get; init; } = 20251;

    /// <summary>Name shown on the Comarch session list.</summary>
    public string ProgramId { get; init; } = "OperatorManager";

    /// <summary>Acronym of the XL operator the application logs on with.</summary>
    public string Operator { get; init; } = string.Empty;

    /// <summary>Password of that operator. XL-API accepts at most 8 characters.</summary>
    public string Password { get; init; } = string.Empty;
}

public sealed class SqlSettings
{
    public string User { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    /// <summary>When empty, the server is resolved from the Comarch registry by database alias.</summary>
    public string? Server { get; init; }

    /// <summary>When empty, the database name is resolved from the Comarch registry by alias.</summary>
    public string? Database { get; init; }
}

public sealed class NewOperatorSettings
{
    /// <summary>CDN.StaKarty.Sta_GIDNumer - 8 means "Magazynierzy".</summary>
    public int PositionId { get; init; } = 8;

    /// <summary>CDN.FrmStruktura.FRS_ID of the branch - 15 means "Magazyn".</summary>
    public int BranchId { get; init; } = 15;

    /// <summary>Domain the default e-mail address is built from: acronym@domain.</summary>
    public string EmailDomain { get; init; } = "gaska.com.pl";
}

public sealed class LabelSettings
{
    public double WidthMm { get; init; } = 60;

    public double HeightMm { get; init; } = 30;
}
