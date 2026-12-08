using Nexus.Core.Models;
namespace Nexus.Core.Abstractions;

public interface IGameRepository
{
    Task<IReadOnlyList<Game>> GetAllAsync(CancellationToken ct = default);
    Task<Game?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<int> CountAsync(CancellationToken ct = default);

    /// <summary>Returns false (and inserts nothing) if the game already exists.</summary>
    Task<bool> TryAddAsync(Game game, CancellationToken ct = default);

    /// <summary>
    /// Insert-or-refresh for scanner results. Returns true if a new row was added, false if an existing
    /// row was refreshed (or the game duplicated another entry). User edits to standalone games are preserved.
    /// </summary>
    Task<bool> UpsertDetectedAsync(Game game, CancellationToken ct = default);

    /// <summary>Saves title, executable, arguments, working directory and artwork paths.</summary>
    Task UpdateAsync(Game game, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task SetFavoriteAsync(long id, bool favorite, CancellationToken ct = default);
    Task SetInstalledAsync(long id, bool installed, CancellationToken ct = default);

    Task<long> BeginSessionAsync(long gameId, DateTimeOffset startedAt, CancellationToken ct = default);
    Task EndSessionAsync(long sessionId, DateTimeOffset endedAt, CancellationToken ct = default);
}
