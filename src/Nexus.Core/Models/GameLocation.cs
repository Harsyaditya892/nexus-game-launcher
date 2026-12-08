namespace Nexus.Core.Models;

public sealed class GameLocation
{
    public long Id { get; set; }
    public string Path { get; set; } = "";
    public DateTimeOffset AddedAt { get; set; }
    public DateTimeOffset? LastScannedAt { get; set; }
}
