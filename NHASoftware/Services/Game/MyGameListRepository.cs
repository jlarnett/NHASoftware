using Microsoft.EntityFrameworkCore;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Game;
public class MyGameListRepository : GenericRepository<MyGameList>, IMyGameListRepository
{
    public MyGameListRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<List<GamePage>> GetGamesForUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _context.MyGameLists
            .AsNoTracking()
            .Where(item => item.OwnerId == userId)
            .OrderByDescending(item => item.Id)
            .Select(item => item.Game!)
            .ToListAsync(cancellationToken);
    }
}