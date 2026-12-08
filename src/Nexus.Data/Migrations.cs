namespace Nexus.Data;

/// <summary>
/// Ordered, append-only list of schema steps. Index + 1 == PRAGMA user_version after applying.
/// Never edit a released step; add a new one.
/// </summary>
internal static class Migrations
{
    public static readonly IReadOnlyList<string> All = new[]
    {
        // v1 — initial schema
        """
        CREATE TABLE game_sources (
            id INTEGER PRIMARY KEY, key TEXT NOT NULL UNIQUE, display_name TEXT NOT NULL);
        INSERT INTO game_sources (id, key, display_name) VALUES
            (0,'standalone','Standalone'),(1,'steam','Steam'),(2,'epic','Epic Games');

        CREATE TABLE games (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            title TEXT NOT NULL,
            source_id INTEGER NOT NULL REFERENCES game_sources(id),
            external_id TEXT,
            install_directory TEXT,
            executable_path TEXT,
            launch_arguments TEXT,
            working_directory TEXT,
            launch_uri TEXT,
            cover_path TEXT,
            background_path TEXT,
            is_installed INTEGER NOT NULL DEFAULT 1,
            last_played_at TEXT,
            total_playtime_seconds INTEGER NOT NULL DEFAULT 0,
            added_at TEXT NOT NULL);
        CREATE UNIQUE INDEX ux_games_source_external ON games(source_id, external_id) WHERE external_id IS NOT NULL;
        CREATE UNIQUE INDEX ux_games_exe ON games(executable_path COLLATE NOCASE) WHERE executable_path IS NOT NULL;

        CREATE TABLE game_locations (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            path TEXT NOT NULL UNIQUE COLLATE NOCASE,
            added_at TEXT NOT NULL,
            last_scanned_at TEXT);

        CREATE TABLE play_sessions (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            started_at TEXT NOT NULL,
            ended_at TEXT,
            duration_seconds INTEGER);
        CREATE INDEX ix_play_sessions_game ON play_sessions(game_id);

        CREATE TABLE favorites (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            added_at TEXT NOT NULL);

        CREATE TABLE themes (
            id TEXT PRIMARY KEY, name TEXT NOT NULL,
            is_builtin INTEGER NOT NULL DEFAULT 0, definition_path TEXT);

        CREATE TABLE user_settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);

        CREATE TABLE controller_settings (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            controller_type TEXT NOT NULL UNIQUE,
            deadzone REAL NOT NULL DEFAULT 0.15,
            vibration_enabled INTEGER NOT NULL DEFAULT 1);
        """
    };
}
