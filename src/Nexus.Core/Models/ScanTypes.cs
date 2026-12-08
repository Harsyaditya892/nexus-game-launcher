namespace Nexus.Core.Models;

public sealed record ScanProgress(string Stage, int Done, int Total, string? Current);

/// <summary>Result of one detector. SourceFound=false means the platform/folder itself was not found.</summary>
public sealed record DetectionResult(IReadOnlyList<Game> Games, IReadOnlyList<string> Messages, bool SourceFound);

public sealed record ScanSummary(int Added, int Updated, int MarkedMissing, IReadOnlyList<string> Messages);

public sealed record ImportResult(bool Added, string Message);
