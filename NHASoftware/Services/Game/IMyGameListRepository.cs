using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Game;
public interface IMyGameListRepository : IGenericRepository<MyGameList>
{
    Task<List<GamePage>> GetGamesForUserAsync(string userId, CancellationToken cancellationToken = default);
}