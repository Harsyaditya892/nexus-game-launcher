using Microsoft.Win32;
using Nexus.Core.Models;
namespace Nexus.Core.Scanning;

/// <summary>Detects installed Steam games from appmanifest files across all Steam library folders.</summary>
public sealed class SteamScanner
{
    private readonly string? _steamRoot;

    // Tools/runtimes that have manifests but are not games (heuristic list).
    private static readonly HashSet<string> IgnoredAppIds = new()
        { "228980", "250820", "1070560", "1391110", "1628350", "1493710" };
    private static readonly string[] IgnoredNamePrefixes =
        { "Steamworks Common Redistributables", "Proton", "Steam Linux Runtime" };

    public SteamScanner(string? steamRoot = null) => _steamRoot = steamRoot;

    public static string? FindSteamRoot()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var cu = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (cu?.GetValue("SteamPath") is string p && Directory.Exists(p)) return Path.GetFullPath(p);
            using var lm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            if (lm?.GetValue("InstallPath") is string q && Directory.Exists(q)) return Path.GetFullPath(q);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return null;
    }

    public DetectionResult Scan()
    {
        var games = new List<Game>();
        var msgs = new List<string>();
        var root = _steamRoot ?? FindSteamRoot();
        if (root == null || !Directory.Exists(root))
        {
            msgs.Add("Steam installation not found.");
            return new DetectionResult(games, msgs, false);
        }

        var seen = new HashSet<string>();
        foreach (var lib in GetLibraryFolders(root, msgs))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) { msgs.Add($"Steam library folder not found: {lib}"); continue; }
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(apps, "appmanifest_*.acf").ToList(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { msgs.Add($"Cannot read {apps}: {ex.Message}"); continue; }

            foreach (var file in files)
            {
                try
                {
                    var g = ReadManifest(file, lib);
                    if (g != null && seen.Add(g.ExternalId!)) games.Add(g);
                }
                catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
                {
                    msgs.Add($"Could not read {Path.GetFileName(file)}: {ex.Message}");
                }
            }
        }
        return new DetectionResult(games, msgs, true);
    }

    private static List<string> GetLibraryFolders(string root, List<string> msgs)
    {
        var result = new List<string>();
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (set.Add(full)) result.Add(full);
        }

        Add(root);
        var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            try
            {
                var libs = VdfParser.Parse(File.ReadAllText(vdf)).GetObject("libraryfolders");
                if (libs != null)
                    foreach (var (key, value) in libs)
                    {
                        if (value is VdfObject o) Add(o.GetString("path"));            // current format
                        else if (value is string s && int.TryParse(key, out _)) Add(s); // legacy format
                    }
            }
            catch (Exception ex) when (ex is IOException or FormatException or UnauthorizedAccessException)
            {
                msgs.Add($"Could not read libraryfolders.vdf: {ex.Message}");
            }
        }
        return result;
    }

    private static Game? ReadManifest(string file, string libraryRoot)
    {
        var state = VdfParser.Parse(File.ReadAllText(file)).GetObject("AppState");
        var appId = state?.GetString("appid");
        var name = state?.GetString("name");
        var installDir = state?.GetString("installdir");
        if (state == null || string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir))
            return null;
        if (IgnoredAppIds.Contains(appId)) return null;
        if (IgnoredNamePrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))) return null;

        // StateFlags bit 4 = fully installed. Skip games that are only partially downloaded.
        if (!int.TryParse(state.GetString("StateFlags"), out var flags) || (flags & 4) == 0) return null;

        var dir = Path.Combine(libraryRoot, "steamapps", "common", installDir);
        return new Game
        {
            Title = name,
            Source = GameSourceType.Steam,
            ExternalId = appId,
            InstallDirectory = dir,
            LaunchUri = $"steam://rungameid/{appId}",
            IsInstalled = Directory.Exists(dir)
        };
    }
}
