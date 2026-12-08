using Nexus.Core.Abstractions;
using Nexus.Core.Models;
using static Nexus.Data.SqlHelpers;
namespace Nexus.Data;

public sealed class SqliteLocationRepository : ILocationRepository
{
    private readonly NexusDatabase _db;
    public SqliteLocationRepository(NexusDatabase db) => _db = db;

    public async Task<IReadOnlyList<GameLocation>> GetAllAsync(CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "SELECT id, path, added_at, last_scanned_at FROM game_locations ORDER BY path COLLATE NOCASE;");
        var list = new List<GameLocation>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(new GameLocation
            {
                Id = r.GetInt64(0), Path = r.GetString(1), AddedAt = ParseDate(r.GetString(2)),
                LastScannedAt = r.IsDBNull(3) ? null : ParseDate(r.GetString(3))
            });
        return list;
    }

    public async Task<GameLocation?> AddAsync(string path, CancellationToken ct = default)
    {
        var full = System.IO.Path.GetFullPath(path)
            .TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
        var now = DateTimeOffset.UtcNow;
        await using var conn = await _db.OpenAsync(ct);
        await using var ins = Cmd(conn, null, "INSERT OR IGNORE INTO game_locations(path, added_at) VALUES($p,$a);", ("$p", full), ("$a", Iso(now)));
        if (await ins.ExecuteNonQueryAsync(ct) == 0) return null;
        await using var id = Cmd(conn, null, "SELECT id FROM game_locations WHERE path=$p;", ("$p", full));
        return new GameLocation { Id = (long)(await id.ExecuteScalarAsync(ct))!, Path = full, AddedAt = now };
    }

    public async Task RemoveAsync(long id, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "DELETE FROM game_locations WHERE id=$id;", ("$id", id));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task MarkScannedAsync(long id, DateTimeOffset when, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "UPDATE game_locations SET last_scanned_at=$w WHERE id=$id;", ("$w", Iso(when)), ("$id", id));
        await cmd.ExecuteNonQueryAsync(ct);
    }
}

public sealed class SqliteSettingsRepository : ISettingsRepository
{
    private readonly NexusDatabase _db;
    public SqliteSettingsRepository(NexusDatabase db) => _db = db;

    public async Task<string?> GetAsync(string key, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null, "SELECT value FROM user_settings WHERE key=$k;", ("$k", key));
        return await cmd.ExecuteScalarAsync(ct) as string;
    }

    public async Task SetAsync(string key, string value, CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = Cmd(conn, null,
            "INSERT INTO user_settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=excluded.value;",
            ("$k", key), ("$v", value));
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
