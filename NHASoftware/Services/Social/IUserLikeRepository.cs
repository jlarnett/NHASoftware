using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
namespace NHA.Website.Software.Services.Social;
public interface IUserLikeRepository : IGenericRepository<UserLikes>
{
    public Task<List<UserLikes>> GetByPostIdsAsync(IEnumerable<int> postIds, CancellationToken cancellationToken = default);
}
