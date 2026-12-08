namespace Nexus.Core.Models;

public enum GameSourceType { Standalone = 0, Steam = 1, Epic = 2 }

public sealed class Game
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public GameSourceType Source { get; set; }
    /// <summary>Platform-specific id (Steam appid, Epic AppName). Null for standalone games.</summary>
    public string? ExternalId { get; set; }
    public string? InstallDirectory { get; set; }
    public string? ExecutablePath { get; set; }
    public string? LaunchArguments { get; set; }
    public string? WorkingDirectory { get; set; }
    /// <summary>Protocol URI (e.g. steam://rungameid/...) for launcher-managed games.</summary>
    public string? LaunchUri { get; set; }
    public string? CoverPath { get; set; }
    public string? BackgroundPath { get; set; }
    public bool IsInstalled { get; set; } = true;
    public bool IsFavorite { get; set; }
    public DateTimeOffset? LastPlayedAt { get; set; }
    public long TotalPlaytimeSeconds { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;
}
