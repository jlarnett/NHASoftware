using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
namespace NHA.Website.Software.Services.Social;
public interface IPostRepository : IGenericRepository<Post>
{
    public Task<List<Post>> GetAllPostsWithIncludesAsync(CancellationToken cancellationToken = default);
    public Task<List<Post>> GetChildPostsWithIncludesAsync(int parentPostId, CancellationToken cancellationToken = default);
    public Task<List<Post>> GetParentPostsWithIncludesAsync(IEnumerable<int> hiddenPostIds, int pageNumber = 1, int pageSize = 10, CancellationToken cancellationToken = default);
    public Task<List<Post>> GetUsersSocialPostsAsync(string userId, int pageNumber = 1, int pageSize = 10, CancellationToken cancellationToken = default);
    public Task<Post?> GetPostByIDWithIncludesAsync(int postId, CancellationToken cancellationToken = default);
    public Task<Dictionary<int, int>> GetCommentCountsByParentPostIdsAsync(IEnumerable<int> parentPostIds, CancellationToken cancellationToken = default);
}
