using Nexus.Core.Models;
namespace Nexus.Core.Abstractions;

public interface ILocationRepository
{
    Task<IReadOnlyList<GameLocation>> GetAllAsync(CancellationToken ct = default);
    /// <summary>Returns null if the path is already registered.</summary>
    Task<GameLocation?> AddAsync(string path, CancellationToken ct = default);
    Task RemoveAsync(long id, CancellationToken ct = default);
    Task MarkScannedAsync(long id, DateTimeOffset when, CancellationToken ct = default);
}

public interface ISettingsRepository
{
    Task<string?> GetAsync(string key, CancellationToken ct = default);
    Task SetAsync(string key, string value, CancellationToken ct = default);
}
