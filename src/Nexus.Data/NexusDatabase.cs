using Microsoft.Data.Sqlite;
namespace Nexus.Data;

public sealed class NexusDatabase
{
    public string FilePath { get; }

    public NexusDatabase(string filePath)
    {
        FilePath = filePath;
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
    }

    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nexus", "nexus.db");

    public async Task<SqliteConnection> OpenAsync(CancellationToken ct = default)
    {
        var cs = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true
        }.ToString();
        var conn = new SqliteConnection(cs);
        await conn.OpenAsync(ct);
        return conn;
    }
}
