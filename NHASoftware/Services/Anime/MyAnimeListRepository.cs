using Microsoft.EntityFrameworkCore;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Anime;
public class MyAnimeListRepository : GenericRepository<MyAnimeList>, IMyAnimeListRepository
{
    public MyAnimeListRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<List<AnimePage>> GetAnimeForUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        return await _context.MyAnimeLists
            .AsNoTracking()
            .Where(item => item.OwnerId == userId)
            .OrderByDescending(item => item.Id)
            .Select(item => item.Anime!)
            .ToListAsync(cancellationToken);
    }
}