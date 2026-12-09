using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
namespace NHA.Website.Software.Services.Social;
public interface IPostImageRepository : IGenericRepository<PostImage>
{
    public Task<bool> HasImagesAttachedAsync(int? postId, CancellationToken cancellationToken = default);
    public Task<List<PostImage>> GetPostImagesAsync(int? postId, CancellationToken cancellationToken = default);
    public Task<PostImage?> GetPostMediaAsync(int? mediaId, CancellationToken cancellationToken = default);
    public Task<HashSet<int>> GetPostIdsWithImagesAsync(IEnumerable<int> postIds, CancellationToken cancellationToken = default);
}
