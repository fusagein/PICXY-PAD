namespace PICXY.Pad.Core.Interfaces;

using PICXY.Pad.Core.Models;

/// <summary>Persistent game library (name + process + assigned profile).</summary>
public interface IGameLibraryStore
{
    Task<IReadOnlyList<GameLibraryEntry>> LoadAllAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(GameLibraryEntry entry, CancellationToken cancellationToken = default);
    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
