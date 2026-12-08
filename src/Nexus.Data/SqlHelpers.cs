using Microsoft.Data.Sqlite;
namespace Nexus.Data;

internal static class SqlHelpers
{
    public static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? tx, string sql, params (string Name, object? Value)[] ps)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return cmd;
    }

    public static string Iso(DateTimeOffset d) => d.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
    public static DateTimeOffset ParseDate(string s) =>
        DateTimeOffset.Parse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind);
}
