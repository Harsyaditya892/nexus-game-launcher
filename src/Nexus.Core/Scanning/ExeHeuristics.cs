namespace Nexus.Core.Scanning;

/// <summary>
/// Heuristic for picking the game executable inside an install folder: ignores installers, redistributables
/// and crash handlers, then prefers the largest remaining .exe within a few levels. It can be wrong; users can
/// always correct the path in the edit dialog.
/// </summary>
public static class ExeHeuristics
{
    private static readonly string[] BadPrefixes =
    {
        "unins", "vcredist", "vc_redist", "dxsetup", "dotnet", "setup", "install", "redist", "updater",
        "ue4prereq", "ueprereq", "crashreport", "crashhandler", "unitycrashhandler", "notification_helper", "cefprocess"
    };
    private static readonly HashSet<string> NoiseDirs = new(StringComparer.OrdinalIgnoreCase)
        { "redist", "_commonredist", "directx", "vcredist", "prerequisites", "prereq", "installers" };

    public static bool IsLikelyNonGame(string fileName)
    {
        var n = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
        return BadPrefixes.Any(n.StartsWith) || n.Contains("crashhandler") || n.Contains("crashreport");
    }

    public static string? PickBest(string root, int maxDepth = 3, CancellationToken ct = default)
    {
        string? best = null;
        long bestSize = -1;
        var opts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
        };
        var queue = new Queue<(string Dir, int Depth)>();
        queue.Enqueue((root, 0));
        while (queue.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (dir, depth) = queue.Dequeue();
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*.exe", opts))
                {
                    if (IsLikelyNonGame(Path.GetFileName(f))) continue;
                    long size;
                    try { size = new FileInfo(f).Length; } catch (IOException) { continue; }
                    if (size > bestSize) { best = f; bestSize = size; }
                }
                if (depth < maxDepth)
                    foreach (var d in Directory.EnumerateDirectories(dir, "*", opts))
                        if (!NoiseDirs.Contains(Path.GetFileName(d))) queue.Enqueue((d, depth + 1));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return best;
    }
}
