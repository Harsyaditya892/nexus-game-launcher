using System.Collections.ObjectModel;
using System.Reflection;
using System.Runtime.InteropServices;
using Nexus.App.Mvvm;
using Nexus.Core.Abstractions;
using Nexus.Core.Launching;
using Nexus.Core.Models;
using Nexus.Core.Services;
using Nexus.Data;

namespace Nexus.App.ViewModels;

public enum LibraryMode { All, Favorites, Recent }

internal static class ScanText
{
    public static string Describe(ScanSummary s)
    {
        var text = $"Scan finished: {s.Added} added, {s.Updated} refreshed, {s.MarkedMissing} newly missing.";
        if (s.Messages.Count > 0) text += " " + string.Join(" ", s.Messages.Take(3)) + (s.Messages.Count > 3 ? $" (+{s.Messages.Count - 3} more)" : "");
        return text;
    }

    public static string Describe(ScanProgress p) =>
        p.Current is null ? $"Scanning {p.Stage}…" : $"Scanning {p.Stage}: {p.Current}";
}

public sealed class HomeViewModel : ViewModelBase
{
    private readonly IGameRepository _repo;
    private int _gameCount;
    public HomeViewModel(IGameRepository repo) => _repo = repo;
    public int GameCount { get => _gameCount; private set { Set(ref _gameCount, value); Raise(nameof(Summary)); } }
    public string Summary => GameCount == 0
        ? "Your library is empty. Open Game Library to add a game or scan your launchers."
        : $"{GameCount} games in your library.";
    public async Task LoadAsync() => GameCount = await _repo.CountAsync();
}

public sealed class LibraryViewModel : ViewModelBase
{
    private readonly IGameRepository _repo;
    private readonly LibraryScanService _scan;
    private readonly GameLauncher _launcher;

    private List<Game> _all = new();
    private LibraryMode _mode;
    private string _search = "";
    private int _platformIndex;
    private int _sortIndex;
    private bool _installedOnly;
    private string _title = "Game Library";
    private bool _isEmpty = true;
    private bool _isBusy;
    private string _status = "";

    public LibraryViewModel(IGameRepository repo, LibraryScanService scan, GameLauncher launcher)
    { _repo = repo; _scan = scan; _launcher = launcher; }

    public ObservableCollection<Game> Games { get; } = new();
    public string Title { get => _title; private set => Set(ref _title, value); }
    public bool IsEmpty { get => _isEmpty; private set => Set(ref _isEmpty, value); }
    public bool IsBusy { get => _isBusy; private set => Set(ref _isBusy, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }

    public string SearchText { get => _search; set { if (Set(ref _search, value ?? "")) Apply(); } }
    public int PlatformIndex { get => _platformIndex; set { if (Set(ref _platformIndex, value)) Apply(); } }
    public int SortIndex { get => _sortIndex; set { if (Set(ref _sortIndex, value)) Apply(); } }
    public bool InstalledOnly { get => _installedOnly; set { if (Set(ref _installedOnly, value)) Apply(); } }

    public async Task LoadAsync(LibraryMode mode)
    {
        _mode = mode;
        Title = mode switch { LibraryMode.Favorites => "Favorites", LibraryMode.Recent => "Recently Played", _ => "Game Library" };
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        try { _all = (await _repo.GetAllAsync()).ToList(); Apply(); }
        catch (Exception ex) { Status = $"Could not load the library: {ex.Message}"; }
    }

    private void Apply()
    {
        IEnumerable<Game> q = _all;
        if (_mode == LibraryMode.Favorites) q = q.Where(g => g.IsFavorite);
        if (_mode == LibraryMode.Recent) q = q.Where(g => g.LastPlayedAt != null);
        if (_installedOnly) q = q.Where(g => g.IsInstalled);
        if (_platformIndex > 0)
        {
            var src = _platformIndex switch { 1 => GameSourceType.Steam, 2 => GameSourceType.Epic, _ => GameSourceType.Standalone };
            q = q.Where(g => g.Source == src);
        }
        if (!string.IsNullOrWhiteSpace(_search))
            q = q.Where(g => g.Title.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase));

        q = _mode == LibraryMode.Recent ? q.OrderByDescending(g => g.LastPlayedAt)
          : _sortIndex switch
          {
              1 => q.OrderByDescending(g => g.LastPlayedAt ?? DateTimeOffset.MinValue).ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase),
              2 => q.OrderByDescending(g => g.TotalPlaytimeSeconds).ThenBy(g => g.Title, StringComparer.OrdinalIgnoreCase),
              _ => q.OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase)
          };

        Games.Clear();
        foreach (var g in q) Games.Add(g);
        IsEmpty = Games.Count == 0;
    }

    public async Task ScanAllAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var progress = new Progress<ScanProgress>(p => Status = ScanText.Describe(p));
            var summary = await _scan.ScanAllAsync(progress);
            Status = ScanText.Describe(summary);
            await ReloadAsync();
        }
        catch (Exception ex) { Status = $"Scan failed: {ex.Message}"; }
        finally { IsBusy = false; }
    }

    public async Task ImportExecutableAsync(string path)
    {
        try
        {
            var r = await _scan.ImportExecutableAsync(path);
            Status = r.Message;
            if (r.Added) await ReloadAsync();
        }
        catch (Exception ex) { Status = $"Import failed: {ex.Message}"; }
    }

    public async Task PlayAsync(Game game)
    {
        try
        {
            var r = await _launcher.LaunchAsync(game);
            Status = r.Status == LaunchStatus.Started ? $"Launched {game.Title}." : r.Message ?? r.Status.ToString();
            if (r.Status == LaunchStatus.MissingExecutable) await _repo.SetInstalledAsync(game.Id, false);
            await ReloadAsync();
        }
        catch (Exception ex) { Status = $"Launch failed: {ex.Message}"; }
    }

    public async Task ToggleFavoriteAsync(Game game)
    {
        try { await _repo.SetFavoriteAsync(game.Id, !game.IsFavorite); await ReloadAsync(); }
        catch (Exception ex) { Status = $"Could not update favorite: {ex.Message}"; }
    }

    public async Task SaveEditAsync(Game game)
    {
        try { await _repo.UpdateAsync(game); Status = $"Saved {game.Title}."; }
        catch (Exception ex) { Status = $"Could not save changes: {ex.Message}"; }
        await ReloadAsync();
    }

    /// <summary>Removes the library entry only. Game files are never touched.</summary>
    public async Task RemoveAsync(Game game)
    {
        try { await _repo.DeleteAsync(game.Id); Status = $"Removed {game.Title} from the library."; }
        catch (Exception ex) { Status = $"Could not remove game: {ex.Message}"; }
        await ReloadAsync();
    }
}

public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ILocationRepository _locations;
    private readonly LibraryScanService _scan;
    private readonly DatabaseMaintenance _maintenance;
    private bool _isBusy;
    private string _status = "";

    public SettingsViewModel(NexusDatabase db, ILocationRepository locations, LibraryScanService scan, DatabaseMaintenance maintenance)
    {
        _locations = locations; _scan = scan; _maintenance = maintenance;
        DatabasePath = db.FilePath;
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText = $"NEXUS {v?.ToString(3) ?? "0.0.0"} — {RuntimeInformation.FrameworkDescription}";
    }

    public string DatabasePath { get; }
    public string VersionText { get; }
    public ObservableCollection<GameLocation> Locations { get; } = new();
    public bool IsBusy { get => _isBusy; private set => Set(ref _isBusy, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }

    public async Task LoadAsync()
    {
        try
        {
            var list = await _locations.GetAllAsync();
            Locations.Clear();
            foreach (var l in list) Locations.Add(l);
        }
        catch (Exception ex) { Status = $"Could not load directories: {ex.Message}"; }
    }

    private async Task RunAsync(Func<Task<string>> work)
    {
        if (IsBusy) return;
        IsBusy = true;
        try { Status = await work(); }
        catch (Exception ex) { Status = $"Failed: {ex.Message}"; }
        finally { IsBusy = false; }
        await LoadAsync();
    }

    private Progress<ScanProgress> Progress() => new(p => Status = ScanText.Describe(p));

    public Task AddLocationAsync(string path) => RunAsync(async () =>
    {
        var loc = await _locations.AddAsync(path);
        if (loc == null) return "That directory is already in the list.";
        return ScanText.Describe(await _scan.ScanLocationAsync(loc, Progress()));
    });

    public Task RescanAsync(GameLocation loc) => RunAsync(async () =>
        ScanText.Describe(await _scan.ScanLocationAsync(loc, Progress())));

    public Task RemoveLocationAsync(GameLocation loc) => RunAsync(async () =>
    {
        await _locations.RemoveAsync(loc.Id);
        return "Directory removed. Games already imported stay in your library.";
    });

    public Task ScanAllAsync() => RunAsync(async () =>
        ScanText.Describe(await _scan.ScanAllAsync(Progress())));

    public Task BackupAsync(string folder) => RunAsync(async () =>
        $"Backup saved to {await _maintenance.BackupAsync(folder)}");

    public Task CheckIntegrityAsync() => RunAsync(async () =>
    {
        var r = await _maintenance.CheckIntegrityAsync();
        return r == "ok" ? "Database integrity check passed." : $"Integrity problems found: {r}";
    });
}
