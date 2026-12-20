using Microsoft.Extensions.Caching.Memory;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Sponsors;

public class SidebarRankingsCache(IMemoryCache cache, IUnitOfWork unitOfWork)
{
    private static readonly object AnimeKey = new();
    private static readonly object GameKey = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(12);

    public async Task<IReadOnlyList<AnimePage>> GetAnimeAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(AnimeKey, out IReadOnlyList<AnimePage>? anime) && anime is not null)
            return anime;

        anime = await unitOfWork.AnimePageRepository.GetTopTenAsync(cancellationToken);
        cache.Set(AnimeKey, anime, CacheDuration);
        return anime;
    }

    public async Task<IReadOnlyList<GamePage>> GetGamesAsync(CancellationToken cancellationToken)
    {
        if (cache.TryGetValue(GameKey, out IReadOnlyList<GamePage>? games) && games is not null)
            return games;

        games = await unitOfWork.GamePageRepository.GetTopTenAsync(cancellationToken);
        cache.Set(GameKey, games, CacheDuration);
        return games;
    }
}