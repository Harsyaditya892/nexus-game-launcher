using Microsoft.Data.Sqlite;
namespace Nexus.Data;

public sealed class DatabaseMaintenance
{
    private readonly NexusDatabase _db;
    public DatabaseMaintenance(NexusDatabase db) => _db = db;

    /// <summary>Writes a consistent copy of the database into the folder and returns the file path.</summary>
    public async Task<string> BackupAsync(string folder, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folder);
        var dest = Path.Combine(folder, $"nexus-backup-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        await using var src = await _db.OpenAsync(ct);
        await Task.Run(() =>
        {
            using var target = new SqliteConnection($"Data Source={dest};Pooling=False");
            target.Open();
            src.BackupDatabase(target);
        }, ct);
        return dest;
    }

    /// <summary>Runs SQLite's integrity check; returns "ok" or a description of the problems.</summary>
    public async Task<string> CheckIntegrityAsync(CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);
        await using var cmd = SqlHelpers.Cmd(conn, null, "PRAGMA integrity_check;");
        var lines = new List<string>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) lines.Add(r.GetString(0));
        return string.Join("; ", lines);
    }
}
