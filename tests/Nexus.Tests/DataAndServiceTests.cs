using Nexus.Core.Launching;
using Nexus.Core.Models;
using Nexus.Core.Scanning;
using Nexus.Core.Services;
using Nexus.Data;
namespace Nexus.Tests;

public class DatabaseTests
{
    [Fact]
    public async Task Initialize_is_idempotent_and_sets_schema_version()
    {
        using var db = await TestDb.CreateAsync();
        await new DatabaseInitializer(db.Db).InitializeAsync(); // second run must not fail
        await using var conn = await db.Db.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        Assert.Equal(1L, (long)(await cmd.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task Same_executable_cannot_be_added_twice_case_insensitive()
    {
        using var db = await TestDb.CreateAsync();
        Assert.True(await db.Games.TryAddAsync(new Game { Title = "A", ExecutablePath = @"C:\G\a.exe" }));
        Assert.False(await db.Games.TryAddAsync(new Game { Title = "A again", ExecutablePath = @"c:\g\A.EXE" }));
        Assert.Equal(1, await db.Games.CountAsync());
    }

    [Fact]
    public async Task Upsert_adds_once_then_refreshes_launcher_games()
    {
        using var db = await TestDb.CreateAsync();
        var g = new Game { Title = "Old", Source = GameSourceType.Steam, ExternalId = "10", LaunchUri = "steam://rungameid/10", InstallDirectory = "x" };
        Assert.True(await db.Games.UpsertDetectedAsync(g));
        g.Title = "New";
        Assert.False(await db.Games.UpsertDetectedAsync(g));
        var all = await db.Games.GetAllAsync();
        var one = Assert.Single(all);
        Assert.Equal("New", one.Title);
    }

    [Fact]
    public async Task Upsert_of_standalone_preserves_user_edits()
    {
        using var db = await TestDb.CreateAsync();
        var g = new Game { Title = "Mine", ExecutablePath = @"C:\G\m.exe", InstallDirectory = @"C:\G" };
        await db.Games.UpsertDetectedAsync(g);
        var saved = (await db.Games.GetAllAsync()).Single();
        saved.Title = "Renamed"; saved.LaunchArguments = "-windowed";
        await db.Games.UpdateAsync(saved);

        Assert.False(await db.Games.UpsertDetectedAsync(new Game { Title = "Mine", ExecutablePath = @"C:\G\m.exe", InstallDirectory = @"C:\G" }));
        var again = (await db.Games.GetAllAsync()).Single();
        Assert.Equal("Renamed", again.Title);
        Assert.Equal("-windowed", again.LaunchArguments);
    }

    [Fact]
    public async Task Favorites_toggle_and_cascade_on_delete()
    {
        using var db = await TestDb.CreateAsync();
        await db.Games.TryAddAsync(new Game { Title = "A", ExecutablePath = @"C:\a.exe" });
        var id = (await db.Games.GetAllAsync()).Single().Id;
        await db.Games.SetFavoriteAsync(id, true);
        Assert.True((await db.Games.GetByIdAsync(id))!.IsFavorite);
        await db.Games.SetFavoriteAsync(id, false);
        Assert.False((await db.Games.GetByIdAsync(id))!.IsFavorite);

        await db.Games.SetFavoriteAsync(id, true);
        var s = await db.Games.BeginSessionAsync(id, DateTimeOffset.UtcNow);
        await db.Games.DeleteAsync(id);
        Assert.Null(await db.Games.GetByIdAsync(id));
        await db.Games.EndSessionAsync(s, DateTimeOffset.UtcNow); // session was cascaded away: must be a harmless no-op
    }

    [Fact]
    public async Task Sessions_accumulate_playtime_and_set_last_played()
    {
        using var db = await TestDb.CreateAsync();
        await db.Games.TryAddAsync(new Game { Title = "A", ExecutablePath = @"C:\a.exe" });
        var id = (await db.Games.GetAllAsync()).Single().Id;
        var t0 = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var s1 = await db.Games.BeginSessionAsync(id, t0);
        await db.Games.EndSessionAsync(s1, t0.AddMinutes(10));
        await db.Games.EndSessionAsync(s1, t0.AddMinutes(99)); // double end must not double count
        var s2 = await db.Games.BeginSessionAsync(id, t0.AddHours(1));
        await db.Games.EndSessionAsync(s2, t0.AddHours(1).AddSeconds(30));

        var g = (await db.Games.GetByIdAsync(id))!;
        Assert.Equal(630, g.TotalPlaytimeSeconds);
        Assert.Equal(t0.AddHours(1), g.LastPlayedAt);
    }

    [Fact]
    public async Task Locations_reject_duplicates_and_settings_persist()
    {
        using var db = await TestDb.CreateAsync();
        Assert.NotNull(await db.Locations.AddAsync(db.Dir.Sub("games")));
        Assert.Null(await db.Locations.AddAsync(db.Dir.Sub("games") + Path.DirectorySeparatorChar));
        Assert.Single(await db.Locations.GetAllAsync());

        var settings = new SqliteSettingsRepository(db.Db);
        Assert.Null(await settings.GetAsync("theme"));
        await settings.SetAsync("theme", "xbox");
        await settings.SetAsync("theme", "nintendo");
        Assert.Equal("nintendo", await settings.GetAsync("theme"));
    }

    [Fact]
    public async Task Backup_creates_a_readable_copy_and_integrity_check_passes()
    {
        using var db = await TestDb.CreateAsync();
        await db.Games.TryAddAsync(new Game { Title = "A", ExecutablePath = @"C:\a.exe" });
        var maint = new DatabaseMaintenance(db.Db);
        var file = await maint.BackupAsync(db.Dir.Sub("backups"));
        Assert.True(File.Exists(file));
        var copy = new SqliteGameRepository(new NexusDatabase(file));
        Assert.Equal(1, await copy.CountAsync());
        Assert.Equal("ok", await maint.CheckIntegrityAsync());
    }
}

public class LibraryScanServiceTests
{
    private static LibraryScanService Make(TestDb db, string steamRoot, string epicDir) =>
        new(db.Games, db.Locations, new SteamScanner(steamRoot), new EpicScanner(epicDir), new FolderScanner());

    [Fact]
    public async Task Import_executable_validates_and_prevents_duplicates()
    {
        using var db = await TestDb.CreateAsync();
        var svc = Make(db, db.Dir.Sub("nosteam"), db.Dir.Sub("noepic"));
        var exe = db.Dir.File("g/game.exe");
        var txt = db.Dir.File("g/readme.txt");

        Assert.True((await svc.ImportExecutableAsync(exe)).Added);
        Assert.False((await svc.ImportExecutableAsync(exe)).Added);
        Assert.False((await svc.ImportExecutableAsync(txt)).Added);
        Assert.False((await svc.ImportExecutableAsync(db.Dir.Sub("missing.exe"))).Added);
        Assert.Equal(1, await db.Games.CountAsync());
    }

    [Fact]
    public async Task Rescan_does_not_duplicate_and_detects_moved_installs()
    {
        using var db = await TestDb.CreateAsync();
        var svc = Make(db, db.Dir.Sub("nosteam"), db.Dir.Sub("noepic"));
        var exe = db.Dir.File("lib/Game/game.exe", 100);
        var loc = (await db.Locations.AddAsync(db.Dir.Sub("lib")))!;

        var first = await svc.ScanLocationAsync(loc);
        var second = await svc.ScanLocationAsync(loc);
        Assert.Equal(1, first.Added);
        Assert.Equal(0, second.Added);
        Assert.Equal(1, await db.Games.CountAsync());

        File.Delete(exe);
        var third = await svc.ScanLocationAsync(loc);
        Assert.Equal(1, third.MarkedMissing);
        Assert.False((await db.Games.GetAllAsync()).Single().IsInstalled);

        db.Dir.File("lib/Game/game.exe", 100); // comes back
        await svc.ScanLocationAsync(loc);
        Assert.True((await db.Games.GetAllAsync()).Single().IsInstalled);
    }

    [Fact]
    public async Task ScanAll_imports_steam_and_epic_and_skips_missing_sources_without_marking_missing()
    {
        using var db = await TestDb.CreateAsync();
        var steam = db.Dir.Sub("Steam");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps", "common", "Alpha"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_1.acf"),
            "\"AppState\" { \"appid\" \"1\" \"name\" \"Alpha\" \"installdir\" \"Alpha\" \"StateFlags\" \"4\" }");

        var svc = Make(db, steam, db.Dir.Sub("noepic"));
        var s = await svc.ScanAllAsync();
        Assert.Equal(1, s.Added);
        Assert.Contains(s.Messages, m => m.Contains("Epic"));

        // Epic missing entirely must not flip an Epic game to missing
        await db.Games.UpsertDetectedAsync(new Game { Title = "E", Source = GameSourceType.Epic, ExternalId = "e", LaunchUri = "x" });
        await svc.ScanAllAsync();
        Assert.True((await db.Games.GetAllAsync()).Single(g => g.Source == GameSourceType.Epic).IsInstalled);
    }
}

public class GameLauncherTests
{
    private static async Task<Game> AddAsync(TestDb db, Game g)
    {
        await db.Games.UpsertDetectedAsync(g);
        return (await db.Games.GetAllAsync()).Single(x => x.Title == g.Title);
    }

    [Fact]
    public async Task Missing_executable_is_reported_without_starting_anything()
    {
        using var db = await TestDb.CreateAsync();
        var starter = new FakeStarter();
        var g = await AddAsync(db, new Game { Title = "G", ExecutablePath = db.Dir.Sub("gone.exe") });
        var res = await new GameLauncher(db.Games, starter, new FakeProbe()).LaunchAsync(g);
        Assert.Equal(LaunchStatus.MissingExecutable, res.Status);
        Assert.Empty(starter.Started);
    }

    [Fact]
    public async Task Game_without_any_launch_method_reports_it()
    {
        using var db = await TestDb.CreateAsync();
        var res = await new GameLauncher(db.Games, new FakeStarter(), new FakeProbe()).LaunchAsync(new Game { Title = "x" });
        Assert.Equal(LaunchStatus.NoLaunchMethod, res.Status);
    }

    [Fact]
    public async Task Start_failure_is_reported_and_no_session_is_recorded()
    {
        using var db = await TestDb.CreateAsync();
        var exe = db.Dir.File("g/game.exe");
        var g = await AddAsync(db, new Game { Title = "G", ExecutablePath = exe, InstallDirectory = db.Dir.Sub("g") });
        var starter = new FakeStarter { Throw = new InvalidOperationException("boom") };
        var res = await new GameLauncher(db.Games, starter, new FakeProbe()).LaunchAsync(g);
        Assert.Equal(LaunchStatus.Failed, res.Status);
        Assert.Contains("boom", res.Message);
        Assert.Null((await db.Games.GetByIdAsync(g.Id))!.LastPlayedAt);
    }

    [Fact]
    public async Task Direct_launch_passes_arguments_and_working_directory_and_tracks_playtime()
    {
        using var db = await TestDb.CreateAsync();
        var dir = db.Dir.Sub("g");
        var exe = db.Dir.File("g/game.exe");
        var g = await AddAsync(db, new Game { Title = "G", ExecutablePath = exe, InstallDirectory = dir, LaunchArguments = "-w" });

        var t = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var starter = new FakeStarter();
        var probe = new FakeProbe { Responder = n => n <= 3 ? new[] { exe } : Array.Empty<string>() };
        var launcher = new GameLauncher(db.Games, starter, probe, () => t, (d, _) => { t += d; return Task.CompletedTask; });

        var res = await launcher.LaunchAsync(g);
        await res.Tracking!;

        var req = Assert.Single(starter.Started);
        Assert.Equal(exe, req.Target);
        Assert.Equal("-w", req.Arguments);
        Assert.Equal(dir, req.WorkingDirectory);
        var after = (await db.Games.GetByIdAsync(g.Id))!;
        Assert.Equal(15, after.TotalPlaytimeSeconds); // 3 polls x 5s, then exit seen
        Assert.NotNull(after.LastPlayedAt);
    }

    [Fact]
    public async Task Launcher_games_start_via_uri_and_never_seen_process_records_zero_playtime()
    {
        using var db = await TestDb.CreateAsync();
        var g = await AddAsync(db, new Game
        {
            Title = "S", Source = GameSourceType.Steam, ExternalId = "5",
            LaunchUri = "steam://rungameid/5", InstallDirectory = db.Dir.Sub("steamgame")
        });
        var t = DateTimeOffset.UtcNow;
        var starter = new FakeStarter();
        var launcher = new GameLauncher(db.Games, starter, new FakeProbe(), () => t, (d, _) => { t += d; return Task.CompletedTask; });

        var res = await launcher.LaunchAsync(g);
        await res.Tracking!;

        Assert.Equal("steam://rungameid/5", Assert.Single(starter.Started).Target);
        var after = (await db.Games.GetByIdAsync(g.Id))!;
        Assert.Equal(0, after.TotalPlaytimeSeconds);
        Assert.NotNull(after.LastPlayedAt);
    }
}
