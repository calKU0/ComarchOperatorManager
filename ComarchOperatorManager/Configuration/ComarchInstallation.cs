using System.IO;
using Microsoft.Win32;

namespace ComarchOperatorManager.Configuration;

/// <summary>
/// Finds the Comarch ERP XL installation folder.
///
/// Only the managed shim (cdn_api20251.net.dll) ships with this application, in lib\. The
/// native cdn_api.dll cannot travel with it: it pulls in three dozen other Comarch libraries
/// and the Clarion runtime, so it has to be loaded from the installation itself. That folder
/// changes with every XL upgrade, hence it is discovered rather than configured.
/// </summary>
public static class ComarchInstallation
{
    private const string NativeLibrary = "cdn_api.dll";

    private const string UninstallKey =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private const string AppPathsKey =
        @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\cdnxl.exe";

    /// <summary>
    /// Returns the folder holding cdn_api.dll. When <paramref name="configuredPath"/> is set it
    /// wins, so an unusual installation can still be pointed at explicitly.
    /// </summary>
    public static string Locate(string? configuredPath = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return HasApi(configuredPath)
                ? configuredPath
                : throw new DirectoryNotFoundException(
                    $"W katalogu podanym w \"Comarch:XlPath\" ({configuredPath}) nie ma {NativeLibrary}.");
        }

        var found = Candidates()
            .Where(HasApi)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            // Newest version first - the folder names carry the release, e.g. "... XL 2025.1".
            .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        return found ?? throw new DirectoryNotFoundException(
            "Nie znaleziono instalacji Comarch ERP XL - brak katalogu z " + NativeLibrary + ". " +
            "Wskaż go w \"Comarch:XlPath\" w appsettings.json.");
    }

    private static IEnumerable<string> Candidates()
    {
        foreach (var path in FromUninstallEntries())
            yield return path;

        if (FromAppPaths() is { } fromAppPaths)
            yield return fromAppPaths;

        foreach (var path in FromProgramFiles())
            yield return path;
    }

    /// <summary>The entry Windows shows in "Apps and features" carries the install location.</summary>
    private static IEnumerable<string> FromUninstallEntries()
    {
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var uninstall = machine.OpenSubKey(UninstallKey);
            if (uninstall is null)
                continue;

            foreach (var name in uninstall.GetSubKeyNames())
            {
                using var entry = uninstall.OpenSubKey(name);

                // "Comarch ERP XL Business Intelligence" is a different product in its own folder.
                if (entry?.GetValue("DisplayName") is not string display ||
                    !display.StartsWith("Comarch ERP XL", StringComparison.OrdinalIgnoreCase) ||
                    display.Contains("Business Intelligence", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (entry.GetValue("InstallLocation") is string location && location.Length > 0)
                    yield return location.TrimEnd('\\');
            }
        }
    }

    /// <summary>Where Windows looks for cdnxl.exe when it is started by name.</summary>
    private static string? FromAppPaths()
    {
        foreach (var view in new[] { RegistryView.Registry32, RegistryView.Registry64 })
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
            using var key = machine.OpenSubKey(AppPathsKey);

            if (key?.GetValue(null) is string executable && executable.Length > 0 &&
                Path.GetDirectoryName(executable.Trim('"')) is { Length: > 0 } folder)
            {
                return folder;
            }
        }

        return null;
    }

    /// <summary>Last resort: the default install location, whatever version sits there.</summary>
    private static IEnumerable<string> FromProgramFiles()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!Directory.Exists(programFiles))
            return [];

        try
        {
            return Directory.GetDirectories(programFiles, "Comarch ERP XL*");
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool HasApi(string folder) =>
        !string.IsNullOrWhiteSpace(folder) && File.Exists(Path.Combine(folder, NativeLibrary));
}
