using Nexus.Core.Abstractions;
using Nexus.Core.Models;
using Nexus.Core.Scanning;
namespace Nexus.Core.Services;

/// <summary>Coordinates detectors and the repository: imports, duplicate prevention, missing-install detection.</summary>
public sealed class LibraryScanService
{
    private readonly IGameRepository _games;
    private readonly ILocationRepository _locations;
    private readonly SteamScanner _steam;
    private readonly EpicScanner _epic;
    private readonly FolderScanner _folders;

    public LibraryScanService(IGameRepository games, ILocationRepository locations,
        SteamScanner steam, EpicScanner epic, FolderScanner folders)
    {
        _games = games; _locations = locations; _steam = steam; _epic = epic; _folders = folders;
    }

    public async Task<ScanSummary> ScanAllAsync(IProgress<ScanProgress>? progress = null, CancellationToken ct = default)
    {
        var msgs = new List<string>();
        int added = 0, updated = 0;

        progress?.Report(new ScanProgress("Steam", 0, 0, null));
        var steam = await Task.Run(() => _steam.Scan(), ct);
        msgs.AddRange(steam.Messages);
        (added, updated) = Add((added, updated), await ApplyAsync(steam, ct));

        progress?.Report(new ScanProgress("Epic Games", 0, 0, null));
        var epic = await Task.Run(() => _epic.Scan(), ct);
        msgs.AddRange(epic.Messages);
        (added, updated) = Add((added, updated), await ApplyAsync(epic, ct));

        foreach (var loc in await _locations.GetAllAsync(ct))
        {
            var r = await ScanFolderInternalAsync(loc, progress, ct);
            msgs.AddRange(r.Messages);
            (added, updated) = Add((added, updated), (r.Added, r.Updated));
        }

        var missing = await RefreshInstallStatusAsync(steam, epic, ct);
        return new ScanSummary(added, updated, missing, msgs);
    }

    public async Task<ScanSummary> ScanLocationAsync(GameLocation location, IProgress<ScanProgress>? progress = null, CancellationToken ct = default)
    {
        var r = await ScanFolderInternalAsync(location, progress, ct);
        var missing = await RefreshInstallStatusAsync(null, null, ct);
        return r with { MarkedMissing = missing };
    }

    public async Task<ImportResult> ImportExecutableAsync(string path, string? title = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return new ImportResult(false, "File not found.");
        if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return new ImportResult(false, "Please select an .exe file.");
        var full = Path.GetFullPath(path);
        var g = new Game
        {
            Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(full) : title.Trim(),
            Source = GameSourceType.Standalone,
            InstallDirectory = Path.GetDirectoryName(full),
            ExecutablePath = full
        };
        return await _games.TryAddAsync(g, ct)
            ? new ImportResult(true, $"Added {g.Title}.")
            : new ImportResult(false, "This game is already in your library.");
    }

    private async Task<ScanSummary> ScanFolderInternalAsync(GameLocation loc, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        var det = await Task.Run(() => _folders.Scan(loc.Path, progress, ct), ct);
        var (a, u) = await ApplyAsync(det, ct);
        if (det.SourceFound) await _locations.MarkScannedAsync(loc.Id, DateTimeOffset.UtcNow, ct);
        return new ScanSummary(a, u, 0, det.Messages);
    }

    private async Task<(int Added, int Updated)> ApplyAsync(DetectionResult det, CancellationToken ct)
    {
        int added = 0, updated = 0;
        foreach (var g in det.Games)
        {
            if (await _games.UpsertDetectedAsync(g, ct)) added++; else updated++;
        }
        return (added, updated);
    }

    private static (int, int) Add((int A, int U) x, (int A, int U) y) => (x.A + y.A, x.U + y.U);

    /// <summary>Flags games whose files/installs are gone (and un-flags ones that came back).</summary>
    private async Task<int> RefreshInstallStatusAsync(DetectionResult? steam, DetectionResult? epic, CancellationToken ct)
    {
        var steamIds = steam is { SourceFound: true } ? steam.Games.Select(g => g.ExternalId!).ToHashSet() : null;
        var epicIds = epic is { SourceFound: true } ? epic.Games.Select(g => g.ExternalId!).ToHashSet() : null;
        var missing = 0;
        foreach (var g in await _games.GetAllAsync(ct))
        {
            bool? installed = g.Source switch
            {
                GameSourceType.Steam when steamIds != null => g.ExternalId != null && steamIds.Contains(g.ExternalId),
                GameSourceType.Epic when epicIds != null => g.ExternalId != null && epicIds.Contains(g.ExternalId),
                GameSourceType.Standalone => !string.IsNullOrEmpty(g.ExecutablePath) && File.Exists(g.ExecutablePath),
                _ => null
            };
            if (installed is bool b && b != g.IsInstalled)
            {
                await _games.SetInstalledAsync(g.Id, b, ct);
                if (!b) missing++;
            }
        }
        return missing;
    }
}
