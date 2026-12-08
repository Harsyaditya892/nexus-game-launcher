# NEXUS architecture & roadmap

## Layout
    src/Nexus.Core   models + interfaces (no UI, no SQLite)           [net8.0]
    src/Nexus.Data   SQLite access, migrations (PRAGMA user_version)   [net8.0]
    src/Nexus.App    WinUI 3 shell, views, view models, themes, DI     [net8.0-windows]
    planned: Nexus.Scanning (Steam/Epic/folders), Nexus.Launching, Nexus.Input (controllers)

## Decisions
- Unpackaged, self-contained Windows App SDK: plain `dotnet build`, no MSIX signing.
- Tiny in-house ViewModelBase/RelayCommand instead of an MVVM library (no extra dependency).
- Themes are ResourceDictionaries (Themes/*.xaml) with fixed keys (Nexus*Brush...). Views never hardcode colors.
  Phase 5 swaps dictionaries at runtime and adds a JSON manifest for community themes.
- Favorites have their own table (as specified); IsFavorite is a JOIN.
- Duplicates: unique (source_id, external_id) and unique executable path (case-insensitive).
- Schema is versioned: append to Migrations.All; never edit released steps.

## Technical risks
- Steam: libraryfolders.vdf and appmanifest_*.acf use Valve's VDF text format (needs a small parser). Steam path from registry (HKCU\Software\Valve\Steam). Launch via steam://rungameid/<appid>, not the exe. Tools/redistributables appear in manifests and must be filtered.
- Epic: manifests are JSON .item files in %ProgramData%\Epic\EpicGamesLauncher\Data\Manifests. Launch via com.epicgames.launcher://apps/<AppName>?action=launch&silent=true; direct exe launch fails for games that need the launcher. Format is undocumented and may change.
- Standalone: choosing the right exe in a folder is heuristic (skip unins*, vcredist, crash handlers, bootstrap exes); user must be able to override.
- Playtime: for URI-launched games the process isn't ours; tracking needs process watching by install path and is approximate.
- Controllers: Microsoft GameInput (Xbox; no official DualShock/DualSense support) vs SDL3 (all four, but needs native interop). Decide in a Phase 4 spike. DualSense haptics/adaptive triggers out of scope unless proven.
- Gamepad focus navigation in WinUI 3 (XYFocus) needs real-hardware testing.

## Roadmap
P1 foundation → P2 import/scanning → P3 launching/playtime → P4 controllers → P5 themes → P6 artwork/plugins.
