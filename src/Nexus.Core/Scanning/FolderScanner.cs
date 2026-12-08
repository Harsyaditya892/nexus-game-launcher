using Nexus.Core.Models;
namespace Nexus.Core.Scanning;

/// <summary>
/// Scans a user-chosen directory: each immediate subfolder is treated as one game. If none yields a game,
/// the folder itself is treated as a single portable game. Never walks beyond ExeHeuristics' depth limit.
/// </summary>
public sealed class FolderScanner
{
    private static readonly HashSet<string> SkippedDirs = new(StringComparer.OrdinalIgnoreCase)
        { "$RECYCLE.BIN", "System Volume Information", "Windows", "Recovery", "PerfLogs" };

    public DetectionResult Scan(string location, IProgress<ScanProgress>? progress = null, CancellationToken ct = default)
    {
        var games = new List<Game>();
        var msgs = new List<string>();
        if (!Directory.Exists(location))
        {
            msgs.Add($"Folder not found: {location}");
            return new DetectionResult(games, msgs, false);
        }

        List<string> subdirs;
        try
        {
            subdirs = Directory.EnumerateDirectories(location, "*", new EnumerationOptions
            {
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
            }).Where(d => !SkippedDirs.Contains(Path.GetFileName(d))).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            msgs.Add($"Cannot read {location}: {ex.Message}");
            return new DetectionResult(games, msgs, true);
        }

        for (var i = 0; i < subdirs.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var dir = subdirs[i];
            progress?.Report(new ScanProgress("Folder", i, subdirs.Count, Path.GetFileName(dir)));
            var exe = ExeHeuristics.PickBest(dir, ct: ct);
            if (exe != null) games.Add(Make(Path.GetFileName(dir), dir, exe));
        }

        if (games.Count == 0)
        {
            var exe = ExeHeuristics.PickBest(location, ct: ct);
            if (exe != null)
            {
                var name = Path.GetFileName(location.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                games.Add(Make(string.IsNullOrEmpty(name) ? Path.GetFileNameWithoutExtension(exe) : name, location, exe));
            }
        }
        progress?.Report(new ScanProgress("Folder", subdirs.Count, subdirs.Count, null));
        return new DetectionResult(games, msgs, true);
    }

    private static Game Make(string title, string dir, string exe) => new()
    {
        Title = title,
        Source = GameSourceType.Standalone,
        InstallDirectory = dir,
        ExecutablePath = Path.GetFullPath(exe)
    };
}
