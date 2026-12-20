using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Anime;
public interface IMyAnimeListRepository : IGenericRepository<MyAnimeList>
{
    Task<List<AnimePage>> GetAnimeForUserAsync(string userId, CancellationToken cancellationToken = default);
}