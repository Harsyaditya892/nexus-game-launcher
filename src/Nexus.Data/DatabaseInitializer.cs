namespace Nexus.Data;

public sealed class DatabaseInitializer
{
    private readonly NexusDatabase _db;
    public DatabaseInitializer(NexusDatabase db) => _db = db;

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await using var conn = await _db.OpenAsync(ct);

        long version;
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA user_version;";
            version = (long)(await cmd.ExecuteScalarAsync(ct))!;
        }

        for (var i = (int)version; i < Migrations.All.Count; i++)
        {
            await using var tx = await conn.BeginTransactionAsync(ct);
            await using var cmd = conn.CreateCommand();
            cmd.Transaction = (Microsoft.Data.Sqlite.SqliteTransaction)tx;
            cmd.CommandText = Migrations.All[i] + $"\nPRAGMA user_version = {i + 1};";
            await cmd.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
        }
    }
}
