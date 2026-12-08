using Nexus.Core.Models;
using Nexus.Core.Scanning;
namespace Nexus.Tests;

public class VdfParserTests
{
    [Fact]
    public void Parses_nested_objects_comments_and_escapes()
    {
        const string text = """
            // comment
            "root"
            {
                "a"   "1"
                "path" "C:\\Games\\Lib"
                "child" { "x" "y" } // trailing
            }
            """;
        var root = VdfParser.Parse(text).GetObject("root")!;
        Assert.Equal("1", root.GetString("a"));
        Assert.Equal(@"C:\Games\Lib", root.GetString("path"));
        Assert.Equal("y", root.GetObject("child")!.GetString("x"));
    }

    [Theory]
    [InlineData("\"a\" {")]
    [InlineData("}")]
    [InlineData("\"a")]
    public void Malformed_input_throws_FormatException(string text) =>
        Assert.Throws<FormatException>(() => VdfParser.Parse(text));
}

public class SteamScannerTests
{
    private static string Acf(string id, string name, string dir, int flags) =>
        $"\"AppState\"\n{{\n \"appid\" \"{id}\"\n \"name\" \"{name}\"\n \"installdir\" \"{dir}\"\n \"StateFlags\" \"{flags}\"\n}}";

    [Fact]
    public void Finds_games_across_multiple_libraries_and_filters_noise()
    {
        using var t = new TempDir();
        var steam = t.Sub("Steam");
        var lib2 = t.Sub("Lib2");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps", "common", "Alpha"));
        Directory.CreateDirectory(Path.Combine(lib2, "steamapps", "common", "Beta"));

        var lib2Escaped = lib2.Replace("\\", "\\\\");
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
            $"\"libraryfolders\"\n{{\n \"0\" {{ \"path\" \"{steam.Replace("\\", "\\\\")}\" }}\n \"1\" {{ \"path\" \"{lib2Escaped}\" }}\n}}");

        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_1.acf"), Acf("1", "Alpha", "Alpha", 4));
        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_2.acf"), Acf("2", "Downloading", "Dl", 1026)); // not fully installed
        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_228980.acf"), Acf("228980", "Steamworks Common Redistributables", "x", 4));
        File.WriteAllText(Path.Combine(lib2, "steamapps", "appmanifest_3.acf"), Acf("3", "Beta", "Beta", 4));
        File.WriteAllText(Path.Combine(lib2, "steamapps", "appmanifest_4.acf"), "not valid vdf {{{");

        var result = new SteamScanner(steam).Scan();

        Assert.True(result.SourceFound);
        Assert.Equal(new[] { "Alpha", "Beta" }, result.Games.Select(g => g.Title).OrderBy(x => x).ToArray());
        Assert.All(result.Games, g => Assert.StartsWith("steam://rungameid/", g.LaunchUri));
        Assert.All(result.Games, g => Assert.True(g.IsInstalled));
        Assert.Contains(result.Messages, m => m.Contains("appmanifest_4.acf"));
    }

    [Fact]
    public void Missing_steam_root_reports_not_found()
    {
        var r = new SteamScanner(Path.Combine(Path.GetTempPath(), "nexus-no-such-" + Guid.NewGuid().ToString("N"))).Scan();
        Assert.False(r.SourceFound);
        Assert.Empty(r.Games);
    }
}

public class EpicScannerTests
{
    [Fact]
    public void Reads_manifests_and_skips_incomplete_and_non_games()
    {
        using var t = new TempDir();
        var install = t.Sub("Epic", "Fortress");
        Directory.CreateDirectory(install);
        var manifests = t.Sub("Manifests");
        Directory.CreateDirectory(manifests);

        File.WriteAllText(Path.Combine(manifests, "a.item"), $$"""
            { "DisplayName":"Fortress","AppName":"Fort1","InstallLocation":"{{install.Replace("\\", "\\\\")}}",
              "LaunchExecutable":"Fort.exe","LaunchCommand":"-nosplash","CatalogNamespace":"ns","CatalogItemId":"item",
              "AppCategories":["public","games","windows"] }
            """);
        File.WriteAllText(Path.Combine(manifests, "b.item"), """
            { "DisplayName":"Half","AppName":"Half1","InstallLocation":"C:\\x","bIsIncompleteInstall":true }
            """);
        File.WriteAllText(Path.Combine(manifests, "c.item"), """
            { "DisplayName":"Tool","AppName":"Tool1","InstallLocation":"C:\\y","AppCategories":["applications"] }
            """);
        File.WriteAllText(Path.Combine(manifests, "d.item"), "{ broken");

        var r = new EpicScanner(manifests).Scan();

        var g = Assert.Single(r.Games);
        Assert.Equal("Fortress", g.Title);
        Assert.Equal(GameSourceType.Epic, g.Source);
        Assert.Equal("Fort1", g.ExternalId);
        Assert.Equal("-nosplash", g.LaunchArguments);
        Assert.Equal(Path.Combine(install, "Fort.exe"), g.ExecutablePath);
        Assert.Equal("com.epicgames.launcher://apps/ns%3Aitem%3AFort1?action=launch&silent=true", g.LaunchUri);
        Assert.Contains(r.Messages, m => m.Contains("d.item"));
    }

    [Fact]
    public void Missing_manifest_folder_reports_not_found() =>
        Assert.False(new EpicScanner(Path.Combine(Path.GetTempPath(), "nexus-no-such-" + Guid.NewGuid().ToString("N"))).Scan().SourceFound);
}

public class FolderScannerTests
{
    [Fact]
    public void Picks_largest_real_exe_and_ignores_installers_and_crash_handlers()
    {
        using var t = new TempDir();
        t.File("lib/GameOne/GameOne.exe", 5000);
        t.File("lib/GameOne/unins000.exe", 90000);
        t.File("lib/GameOne/UnityCrashHandler64.exe", 80000);
        t.File("lib/GameOne/redist/vcredist_x64.exe", 99999);
        t.File("lib/GameTwo/bin/Two.exe", 3000);
        t.File("lib/Empty/readme.txt", 5);

        var r = new FolderScanner().Scan(t.Sub("lib"));

        Assert.Equal(2, r.Games.Count);
        var one = r.Games.Single(g => g.Title == "GameOne");
        Assert.EndsWith("GameOne.exe", one.ExecutablePath);
        Assert.All(r.Games, g => Assert.Equal(GameSourceType.Standalone, g.Source));
    }

    [Fact]
    public void Folder_without_game_subfolders_is_treated_as_single_portable_game()
    {
        using var t = new TempDir();
        t.File("Portable/portable.exe", 100);
        var r = new FolderScanner().Scan(t.Sub("Portable"));
        var g = Assert.Single(r.Games);
        Assert.Equal("Portable", g.Title);
    }

    [Fact]
    public void Missing_folder_reports_error_message()
    {
        var r = new FolderScanner().Scan(Path.Combine(Path.GetTempPath(), "nexus-no-such-" + Guid.NewGuid().ToString("N")));
        Assert.False(r.SourceFound);
        Assert.Single(r.Messages);
    }
}
