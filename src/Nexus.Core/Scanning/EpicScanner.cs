using System.Text.Json;
using Nexus.Core.Models;
namespace Nexus.Core.Scanning;

/// <summary>
/// Detects Epic Games Launcher installs from the launcher's local .item manifests.
/// The manifest format is undocumented by Epic and may change.
/// </summary>
public sealed class EpicScanner
{
    private readonly string _dir;
    public EpicScanner(string? manifestDirectory = null) => _dir = manifestDirectory ?? DefaultManifestDirectory();

    public static string DefaultManifestDirectory() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic", "EpicGamesLauncher", "Data", "Manifests");

    public DetectionResult Scan()
    {
        var games = new List<Game>();
        var msgs = new List<string>();
        if (!Directory.Exists(_dir))
        {
            msgs.Add("Epic Games Launcher manifests not found.");
            return new DetectionResult(games, msgs, false);
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(_dir, "*.item").ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            msgs.Add($"Cannot read Epic manifests: {ex.Message}");
            return new DetectionResult(games, msgs, false);
        }

        foreach (var file in files)
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var g = Read(doc.RootElement);
                if (g != null && seen.Add(g.ExternalId!)) games.Add(g);
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                msgs.Add($"Could not read {Path.GetFileName(file)}: {ex.Message}");
            }
        }
        return new DetectionResult(games, msgs, true);
    }

    private static Game? Read(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        if (e.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) return null;

        var appName = Str(e, "AppName");
        var name = Str(e, "DisplayName");
        var location = Str(e, "InstallLocation");
        if (string.IsNullOrWhiteSpace(appName) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(location)) return null;

        // Skip DLC/engine/tools when categories are present and don't include "games".
        if (e.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array)
        {
            var isGame = cats.EnumerateArray().Any(c => c.ValueKind == JsonValueKind.String &&
                string.Equals(c.GetString(), "games", StringComparison.OrdinalIgnoreCase));
            if (!isGame) return null;
        }

        var ns = Str(e, "CatalogNamespace");
        var item = Str(e, "CatalogItemId");
        var uri = (!string.IsNullOrEmpty(ns) && !string.IsNullOrEmpty(item))
            ? $"com.epicgames.launcher://apps/{Uri.EscapeDataString(ns)}%3A{Uri.EscapeDataString(item)}%3A{Uri.EscapeDataString(appName)}?action=launch&silent=true"
            : $"com.epicgames.launcher://apps/{Uri.EscapeDataString(appName)}?action=launch&silent=true";

        var exe = Str(e, "LaunchExecutable");
        return new Game
        {
            Title = name,
            Source = GameSourceType.Epic,
            ExternalId = appName,
            InstallDirectory = location,
            ExecutablePath = string.IsNullOrWhiteSpace(exe) ? null : Path.Combine(location, exe),
            LaunchArguments = NullIfBlank(Str(e, "LaunchCommand")),
            LaunchUri = uri,
            IsInstalled = Directory.Exists(location)
        };
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
