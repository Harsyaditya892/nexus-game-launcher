using Microsoft.Data.Sqlite;
using Nexus.Core.Abstractions;
using Nexus.Core.Models;
using static Nexus.Data.SqlHelpers;
namespace Nexus.Data;

public sealed class SqliteGameRepository : IGameRepository
{
    private readonly NexusDatabase _db;
    public SqliteGameRepository(NexusDatabase db) => _db = db;

    private const string SelectSql = """
        SELECT g.id, g.title, g.source_id, g.external_id, g.install_directory, g.executable_path,
               g.launch_arguments, g.working_directory, g.launch_uri, g.cover_path, g.background_path,
               g.is_installed, g.last_played_at, g.total_playtime_seconds, g.added_at,
               (f.game_id IS NOT NULL) AS is_favorite
        FROM games g LEFT JOIN favorites f ON f.game_id = g.id
        """;

    public async Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, SelectSql + " ORDER BY g.title COLLATE NOCASE;");
        var list = new List<Game>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) list.Add(Map(r));
        return list;
    }

    public async Task<Game?> GetByIdAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, SelectSql + " WHERE g.id = $id;", ("$id", id));
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? Map(r) : null;
    }

    public async Task<int> CountAsync(CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "SELECT COUNT(*) FROM games;");
        return (int)(long)(await cmd.ExecuteScalarAsync(ct))!;
    }

    public async Task<bool> TryAddAsync(Game g, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        return await InsertAsync(conn, null, g, ct);
    }

    public async Task<bool> UpsertDetectedAsync(Game g, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        int n;
        if (g.ExternalId != null)
        {
            await using var up = Cmd(conn, tx,
                "UPDATE games SET title=$t, install_directory=$d, launch_uri=$u, is_installed=1 WHERE source_id=$s AND external_id=$e;",
                ("$t", g.Title), ("$d", g.InstallDirectory), ("$u", g.LaunchUri), ("$s", (int)g.Source), ("$e", g.ExternalId));
            n = await up.ExecuteNonQueryAsync(ct);
        }
        else
        {
            // Standalone: refresh only status; never overwrite the user's title/arguments.
            await using var up = Cmd(conn, tx,
                "UPDATE games SET is_installed=1, install_directory=COALESCE(install_directory,$d) WHERE source_id=$s AND executable_path=$x COLLATE NOCASE;",
                ("$d", g.InstallDirectory), ("$s", (int)g.Source), ("$x", g.ExecutablePath));
            n = await up.ExecuteNonQueryAsync(ct);
        }
        var added = n == 0 && await InsertAsync(conn, tx, g, ct);
        await tx.CommitAsync(ct);
        return added;
    }

    public async Task UpdateAsync(Game g, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null,
            "UPDATE games SET title=$t, executable_path=$x, launch_arguments=$a, working_directory=$w, cover_path=$c, background_path=$b WHERE id=$id;",
            ("$t", g.Title), ("$x", g.ExecutablePath), ("$a", g.LaunchArguments), ("$w", g.WorkingDirectory),
            ("$c", g.CoverPath), ("$b", g.BackgroundPath), ("$id", g.Id));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "DELETE FROM games WHERE id=$id;", ("$id", id));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetFavoriteAsync(long id, bool favorite, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = favorite
            ? Cmd(conn, null, "INSERT OR IGNORE INTO favorites(game_id, added_at) VALUES($id,$now);", ("$id", id), ("$now", Iso(DateTimeOffset.UtcNow)))
            : Cmd(conn, null, "DELETE FROM favorites WHERE game_id=$id;", ("$id", id));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task SetInstalledAsync(long id, bool installed, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "UPDATE games SET is_installed=$i WHERE id=$id;", ("$i", installed ? 1 : 0), ("$id", id));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<long> BeginSessionAsync(long gameId, DateTimeOffset startedAt, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        long id;
        await using (var ins = Cmd(conn, tx, "INSERT INTO play_sessions(game_id, started_at) VALUES($g,$s); SELECT last_insert_rowid();",
            ("$g", gameId), ("$s", Iso(startedAt))))
            id = (long)(await ins.ExecuteScalarAsync(ct))!;
        await using (var up = Cmd(conn, tx, "UPDATE games SET last_played_at=$s WHERE id=$g;", ("$s", Iso(startedAt)), ("$g", gameId)))
            await up.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return id;
    }

    public async Task EndSessionAsync(long sessionId, DateTimeOffset endedAt, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var tx = (SqliteTransaction)await conn.BeginTransactionAsync(ct);
        long gameId; DateTimeOffset started;
        await using (var sel = Cmd(conn, tx, "SELECT game_id, started_at FROM play_sessions WHERE id=$id AND ended_at IS NULL;", ("$id", sessionId)))
        await using (var r = await sel.ExecuteReaderAsync(ct))
        {
            if (!await r.ReadAsync(ct)) return; // unknown or already closed
            gameId = r.GetInt64(0);
            started = ParseDate(r.GetString(1));
        }
        var secs = (long)Math.Max(0, (endedAt - started).TotalSeconds);
        await using (var u1 = Cmd(conn, tx, "UPDATE play_sessions SET ended_at=$e, duration_seconds=$d WHERE id=$id;",
            ("$e", Iso(endedAt)), ("$d", secs), ("$id", sessionId)))
            await u1.ExecuteNonQueryAsync(ct);
        await using (var u2 = Cmd(conn, tx, "UPDATE games SET total_playtime_seconds = total_playtime_seconds + $d WHERE id=$g;",
            ("$d", secs), ("$g", gameId)))
            await u2.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static async Task<bool> InsertAsync(SqliteConnection conn, SqliteTransaction? tx, Game g, CancellationToken ct)
    {
        await using var cmd = Cmd(conn, tx, """
            INSERT OR IGNORE INTO games
              (title, source_id, external_id, install_directory, executable_path, launch_arguments,
               working_directory, launch_uri, cover_path, background_path, is_installed, added_at)
            VALUES ($t,$s,$e,$d,$x,$a,$w,$u,$c,$b,$i,$added);
            """,
            ("$t", g.Title), ("$s", (int)g.Source), ("$e", g.ExternalId), ("$d", g.InstallDirectory),
            ("$x", g.ExecutablePath), ("$a", g.LaunchArguments), ("$w", g.WorkingDirectory), ("$u", g.LaunchUri),
            ("$c", g.CoverPath), ("$b", g.BackgroundPath), ("$i", g.IsInstalled ? 1 : 0), ("$added", Iso(g.AddedAt)));
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static Game Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Title = r.GetString(1),
        Source = (GameSourceType)r.GetInt32(2),
        ExternalId = r.IsDBNull(3) ? null : r.GetString(3),
        InstallDirectory = r.IsDBNull(4) ? null : r.GetString(4),
        ExecutablePath = r.IsDBNull(5) ? null : r.GetString(5),
        LaunchArguments = r.IsDBNull(6) ? null : r.GetString(6),
        WorkingDirectory = r.IsDBNull(7) ? null : r.GetString(7),
        LaunchUri = r.IsDBNull(8) ? null : r.GetString(8),
        CoverPath = r.IsDBNull(9) ? null : r.GetString(9),
        BackgroundPath = r.IsDBNull(10) ? null : r.GetString(10),
        IsInstalled = r.GetInt32(11) != 0,
        LastPlayedAt = r.IsDBNull(12) ? null : ParseDate(r.GetString(12)),
        TotalPlaytimeSeconds = r.GetInt64(13),
        AddedAt = ParseDate(r.GetString(14)),
        IsFavorite = r.GetInt32(15) != 0
    };
}
