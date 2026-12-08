using System.Diagnostics;
using Nexus.Core.Abstractions;
using Nexus.Core.Models;
namespace Nexus.Core.Launching;

public enum LaunchStatus { Started, MissingExecutable, NoLaunchMethod, Failed }
public sealed record LaunchResult(LaunchStatus Status, string? Message = null, Task? Tracking = null);
public sealed record ProcessStartRequest(string Target, string? Arguments, string? WorkingDirectory);

public interface IProcessStarter { void Start(ProcessStartRequest request); }
public interface IProcessProbe { IReadOnlyCollection<string> GetRunningImagePaths(); }

/// <summary>Starts via the shell, so the game is independent of NEXUS (closing NEXUS never kills it).</summary>
public sealed class SystemProcessStarter : IProcessStarter
{
    public void Start(ProcessStartRequest r)
    {
        using var p = Process.Start(new ProcessStartInfo
        {
            FileName = r.Target,
            Arguments = r.Arguments ?? "",
            WorkingDirectory = r.WorkingDirectory ?? "",
            UseShellExecute = true
        });
    }
}

/// <summary>Lists image paths of running processes. Processes we lack access to (e.g. elevated) are skipped.</summary>
public sealed class SystemProcessProbe : IProcessProbe
{
    public IReadOnlyCollection<string> GetRunningImagePaths()
    {
        var list = new List<string>();
        foreach (var p in Process.GetProcesses())
        {
            try { if (p.MainModule?.FileName is { } f) list.Add(f); }
            catch (Exception) { /* access denied / exited */ }
            finally { p.Dispose(); }
        }
        return list;
    }
}

public sealed class GameLauncher
{
    private readonly IGameRepository _repo;
    private readonly IProcessStarter _starter;
    private readonly IProcessProbe _probe;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    /// <summary>How long to wait for a game process to appear before giving up on tracking.</summary>
    public TimeSpan DetectionWindow { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    public GameLauncher(IGameRepository repo, IProcessStarter starter, IProcessProbe probe,
        Func<DateTimeOffset>? clock = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _repo = repo; _starter = starter; _probe = probe;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _delay = delay ?? Task.Delay;
    }

    public async Task<LaunchResult> LaunchAsync(Game game, CancellationToken ct = default)
    {
        ProcessStartRequest request;
        string? watchDir;

        var hasExe = !string.IsNullOrWhiteSpace(game.ExecutablePath);
        var useUri = !string.IsNullOrWhiteSpace(game.LaunchUri) && (game.Source != GameSourceType.Standalone || !hasExe);
        if (useUri)
        {
            request = new ProcessStartRequest(game.LaunchUri!, null, null);
            watchDir = game.InstallDirectory;
        }
        else if (hasExe)
        {
            var exe = game.ExecutablePath!;
            if (!File.Exists(exe)) return new LaunchResult(LaunchStatus.MissingExecutable, $"Executable not found: {exe}");
            var wd = !string.IsNullOrWhiteSpace(game.WorkingDirectory) ? game.WorkingDirectory : Path.GetDirectoryName(exe);
            if (!string.IsNullOrEmpty(wd) && !Directory.Exists(wd))
                return new LaunchResult(LaunchStatus.Failed, $"Working directory not found: {wd}");
            request = new ProcessStartRequest(exe, NullIfBlank(game.LaunchArguments), wd);
            watchDir = game.InstallDirectory ?? Path.GetDirectoryName(exe);
        }
        else
        {
            return new LaunchResult(LaunchStatus.NoLaunchMethod, "This game has no executable or launcher link. Edit it to set one.");
        }

        try { _starter.Start(request); }
        catch (Exception ex) { return new LaunchResult(LaunchStatus.Failed, $"Could not start the game: {ex.Message}"); }

        var start = _clock();
        var sessionId = await _repo.BeginSessionAsync(game.Id, start, ct);
        var tracking = Task.Run(() => TrackAsync(sessionId, watchDir, start), CancellationToken.None);
        return new LaunchResult(LaunchStatus.Started, null, tracking);
    }

    /// <summary>
    /// Playtime = time from launch until no process remains under the game's install folder.
    /// Best-effort: tracking only runs while NEXUS is open, and elevated games can't be inspected.
    /// </summary>
    private async Task TrackAsync(long sessionId, string? watchDir, DateTimeOffset start)
    {
        try
        {
            var seen = false;
            var prefix = watchDir == null ? null
                : Path.GetFullPath(watchDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (prefix != null)
            {
                var deadline = start + DetectionWindow;
                while (true)
                {
                    var running = _probe.GetRunningImagePaths().Any(p => p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                    if (running) seen = true;
                    else if (seen || _clock() >= deadline) break;
                    await _delay(PollInterval, CancellationToken.None);
                }
            }
            await _repo.EndSessionAsync(sessionId, seen ? _clock() : start);
        }
        catch (Exception) { /* playtime tracking is best-effort and must never crash the app */ }
    }

    private static string? NullIfBlank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
