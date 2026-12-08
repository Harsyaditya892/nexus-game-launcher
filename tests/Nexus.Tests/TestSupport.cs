using Microsoft.Data.Sqlite;
using Nexus.Core.Launching;
using Nexus.Data;
namespace Nexus.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "nexus-tests-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public string Sub(params string[] parts) => System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());

    public string File(string relative, int size = 10)
    {
        var p = Sub(relative.Split('/'));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
        System.IO.File.WriteAllBytes(p, new byte[size]);
        return p;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(Path, true); } catch (IOException) { }
    }
}

public sealed class TestDb : IDisposable
{
    public TempDir Dir { get; }
    public NexusDatabase Db { get; }
    public SqliteGameRepository Games { get; }
    public SqliteLocationRepository Locations { get; }

    private TestDb(TempDir dir, NexusDatabase db)
    {
        Dir = dir; Db = db; Games = new(db); Locations = new(db);
    }

    public static async Task<TestDb> CreateAsync()
    {
        var dir = new TempDir();
        var db = new NexusDatabase(dir.Sub("nexus.db"));
        await new DatabaseInitializer(db).InitializeAsync();
        return new TestDb(dir, db);
    }

    public void Dispose() => Dir.Dispose();
}

public sealed class FakeStarter : IProcessStarter
{
    public List<ProcessStartRequest> Started { get; } = new();
    public Exception? Throw { get; set; }
    public void Start(ProcessStartRequest request)
    {
        if (Throw != null) throw Throw;
        Started.Add(request);
    }
}

public sealed class FakeProbe : IProcessProbe
{
    public int Calls { get; private set; }
    public Func<int, IReadOnlyCollection<string>> Responder { get; set; } = _ => Array.Empty<string>();
    public IReadOnlyCollection<string> GetRunningImagePaths() => Responder(++Calls);
}
