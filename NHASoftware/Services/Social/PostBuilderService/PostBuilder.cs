using AutoMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using NHA.Website.Software.Caching;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.CookieMonster;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Social.PostBuilderService;

public class PostBuilder : IPostBuilder
{
    private readonly ICacheLoadingManager _cacheLoadingManager;
    private readonly IMemoryCache _memoryCache;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ICookieMonster _cookieMonster;

    public PostBuilder(ICacheLoadingManager cacheLoadingManager,
        IMemoryCache memoryCache,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor httpContextAccessor,
        ICookieMonster cookieMonster)
    {
        _cacheLoadingManager = cacheLoadingManager;
        _memoryCache = memoryCache;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _userManager = userManager;
        _httpContextAccessor = httpContextAccessor;
        _cookieMonster = cookieMonster;
    }

    /// <summary>
    /// Retrieves a paged list of parent posts in DB. Fully populates the PostDTOs & handles caching.
    /// </summary>
    /// <returns>a paged list of parent posts in DB in PostDTO format</returns>
    public async Task<List<PostDTO>> RetrieveParentPosts(int pageNumber = 1, int pageSize = 10, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1) pageNumber = 1;
        if (pageSize < 1) pageSize = 10;

        var shouldReloadCache = _cacheLoadingManager.ShouldCacheReload(CachingKeys.Posts);
        var sessionId = _cookieMonster.TryRetrieveCookie(CookieKeys.Session);
        var cacheKey = $"{CachingKeys.PopulatedPostDTOs}_{sessionId}_{pageNumber}_{pageSize}";

        if (!_memoryCache.TryGetValue(cacheKey, out List<PostDTO>? populatedPostDTOs) || shouldReloadCache)
        {
            populatedPostDTOs = await GeneratePostDTOList(await RetrieveParentPostFromRepository(pageNumber, pageSize, cancellationToken), cancellationToken);
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));

            _memoryCache.Set(cacheKey, populatedPostDTOs, cacheEntryOptions);
        }

        var responsePostDTOs = ClonePostDTOs(populatedPostDTOs!);
        await PopulateReactionDetails(responsePostDTOs, cancellationToken);
        return responsePostDTOs;
    }

    /// <summary>
    /// Retrieves list of post comments for specified postId.
    /// Returns list of PostDTO with details fully populated for use. 
    /// </summary>
    /// <param name="id">PostId to obtain comments for</param>
    /// <returns>List of comment PostDTOs</returns>
    public async Task<List<PostDTO>> FindPostChildren(int? id, CancellationToken cancellationToken = default)
    {
        var posts = await _unitOfWork.PostRepository.GetAllPostsWithIncludesAsync(cancellationToken);
        var childrenPosts = posts.Where(p => p.ParentPostId == id && p.IsHiddenFromUserProfile == false).ToList();
        var postsDTOs = childrenPosts.Select(_mapper.Map<Post, PostDTO>).ToList();
        return await PopulatePostDTODetails(postsDTOs, cancellationToken);
    }

    /// <summary>
    /// Gets all social posts for supplied userId. Populates the PostDTO like details. 
    /// </summary>
    /// <param name="userId">Users Identity Id you want posts for</param>
    /// <returns>postsDto IEnumerable</returns>
    public async Task<List<PostDTO>> GetAllPostForUser(string userId, int pageNumber = 1, int pageSize = 10, CancellationToken cancellationToken = default)
    {
        var posts = await _unitOfWork.PostRepository.GetUsersSocialPostsAsync(userId, pageNumber, pageSize, cancellationToken);
        var postDTOs = posts.Select(_mapper.Map<Post, PostDTO>).ToList();
        return await PopulatePostDTODetails(postDTOs, cancellationToken);
    }

    /// <summary>
    /// Gets the total number of comments for supplied postId.
    /// </summary>
    /// <param name="postId">postId to retrieve # of comments for</param>
    /// <returns>integer number of comments</returns>
    public async Task<int> GetCommentCountForPost(int? postId, CancellationToken cancellationToken = default)
    {
        return await _unitOfWork.PostRepository.CountAsync(p =>
            p.ParentPostId == postId && p.IsHiddenFromUserProfile == false && p.IsDeletedFlag == false, cancellationToken);
    }

    public async Task<PostDTO> LocateNewlyCreatedPost(Post post, CancellationToken cancellationToken = default)
    {
        var newPost = (await _unitOfWork.PostRepository.FindAsync(p =>
            p.Summary.Equals(post.Summary) && p.UserId!.Equals(post.UserId) && p.CreationDate.Equals(post.CreationDate), cancellationToken)).FirstOrDefault();

        //Populating the postDto
        if (newPost != null)
        {
            var newPostWithIncludes = await _unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(newPost.Id.GetValueOrDefault(), cancellationToken);
            var postDto = await PopulatePostDto(_mapper.Map<Post, PostDTO>(newPostWithIncludes!), [], cancellationToken);
            return postDto;
        }

        return new PostDTO();
    }

    /// <summary>
    /// Takes in IEnumerable<Post> retrieved from repository & finishes populating the postDTO objects.
    /// </summary>
    /// <param name="posts">IEnumerable<Post></param>
    /// <returns>Populated list of postDTOs ready for use</returns>
    private async Task<List<PostDTO>> GeneratePostDTOList(IEnumerable<Post> posts, CancellationToken cancellationToken)
    {
        var postDTOs = posts.Select(_mapper.Map<Post, PostDTO>).ToList();
        await PopulatePostContentDetails(postDTOs, cancellationToken);
        return postDTOs;
    }

    private async Task<List<PostDTO>> PopulatePostDTODetails(List<PostDTO> postDTOs, CancellationToken cancellationToken)
    {
        await PopulatePostContentDetails(postDTOs, cancellationToken);
        await PopulateReactionDetails(postDTOs, cancellationToken);
        return postDTOs;
    }

    private async Task PopulatePostContentDetails(List<PostDTO> postDTOs, CancellationToken cancellationToken)
    {
        var postIds = postDTOs.Where(dto => dto.Id.HasValue).Select(dto => dto.Id!.Value).Distinct().ToList();

        if (postIds.Count == 0)
        {
            return;
        }

        var postIdsWithMedia = await _unitOfWork.PostImageRepository.GetPostIdsWithImagesAsync(postIds, cancellationToken);
        var commentCounts = await _unitOfWork.PostRepository.GetCommentCountsByParentPostIdsAsync(postIds, cancellationToken);

        foreach (var dto in postDTOs)
        {
            dto.LikeCount = null;
            dto.DislikeCount = null;
            dto.UserLikedPost = false;
            dto.UserDislikedPost = false;
            dto.CommentCount = dto.Id.HasValue ? commentCounts.GetValueOrDefault(dto.Id.Value) : 0;
            dto.HasMediaAttached = dto.Id.HasValue && postIdsWithMedia.Contains(dto.Id.Value);
        }
    }

    private async Task PopulateReactionDetails(List<PostDTO> postDTOs, CancellationToken cancellationToken)
    {
        var postIds = postDTOs.Where(dto => dto.Id.HasValue).Select(dto => dto.Id!.Value).Distinct().ToList();

        if (postIds.Count == 0)
        {
            return;
        }

        var userLikes = await _unitOfWork.UserLikeRepository.GetByPostIdsAsync(postIds, cancellationToken);
        var likesByPostId = userLikes.ToLookup(userLike => userLike.PostId);
        var currentUserId = GetCurrentUserId();

        foreach (var dto in postDTOs)
        {
            ApplyReactionDetails(dto, likesByPostId, currentUserId);
        }
    }

    private string GetCurrentUserId()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        return principal is null ? string.Empty : _userManager.GetUserId(principal) ?? string.Empty;
    }

    private static void ApplyReactionDetails(PostDTO dto, ILookup<int, UserLikes> likesByPostId, string currentUserId)
    {
        if (!dto.Id.HasValue)
        {
            return;
        }

        var likesForPost = likesByPostId[dto.Id.Value];
        dto.LikeCount = likesForPost.Count(userLike => !userLike.IsDislike);
        dto.DislikeCount = likesForPost.Count(userLike => userLike.IsDislike);
        dto.UserLikedPost = !string.IsNullOrEmpty(currentUserId)
            && likesForPost.Any(userLike => !userLike.IsDislike && userLike.UserId == currentUserId);
        dto.UserDislikedPost = !string.IsNullOrEmpty(currentUserId)
            && likesForPost.Any(userLike => userLike.IsDislike && userLike.UserId == currentUserId);
    }

    private static List<PostDTO> ClonePostDTOs(IEnumerable<PostDTO> postDTOs)
    {
        return postDTOs.Select(dto => new PostDTO
        {
            Id = dto.Id,
            Summary = dto.Summary,
            CreationDate = dto.CreationDate,
            UserId = dto.UserId,
            User = dto.User,
            ParentPostId = dto.ParentPostId,
            ParentPost = dto.ParentPost,
            LikeCount = dto.LikeCount,
            DislikeCount = dto.DislikeCount,
            CommentCount = dto.CommentCount,
            UserDislikedPost = dto.UserDislikedPost,
            UserLikedPost = dto.UserLikedPost,
            MediaFiles = dto.MediaFiles,
            HasMediaAttached = dto.HasMediaAttached,
            UUID = dto.UUID,
            UserLastActiveTime = null
        }).ToList();
    }

    public async Task<PostDTO> PopulatePostDto(PostDTO dto, List<UserLikes> userLikes, CancellationToken cancellationToken = default)
    {
        if (!dto.Id.HasValue)
        {
            return dto;
        }

        var postId = dto.Id.Value;
        var postIdsWithMedia = await _unitOfWork.PostImageRepository.GetPostIdsWithImagesAsync([postId], cancellationToken);
        var commentCounts = await _unitOfWork.PostRepository.GetCommentCountsByParentPostIdsAsync([postId], cancellationToken);
        dto.CommentCount = commentCounts.GetValueOrDefault(postId);
        dto.HasMediaAttached = postIdsWithMedia.Contains(postId);
        ApplyReactionDetails(dto, userLikes.ToLookup(userLike => userLike.PostId), GetCurrentUserId());
        return dto;
    }

    /// <summary>
    /// Retrieves a page of parent posts from PostRepository after excluding session-hidden posts.
    /// </summary>
    /// <returns>IEnumerable of posts retrieved from DB.</returns>
    private async Task<IEnumerable<Post>> RetrieveParentPostFromRepository(int pageNumber, int pageSize, CancellationToken cancellationToken)
    {
        //Locate ALL hidden post for session Id
        var sessionId = _cookieMonster.TryRetrieveCookie(CookieKeys.Session);
        HashSet<int> hiddenPosts = [];
        
        if(sessionId != null)
        {
            var hiddenPostIds = (await _unitOfWork.HiddenPostRepository
                .FindAsync(hp => hp.SessionId.Equals(sessionId), cancellationToken))
                .Select(c => c.PostId);
            hiddenPosts = [.. hiddenPostIds];
        }

        return await _unitOfWork.PostRepository.GetParentPostsWithIncludesAsync(hiddenPosts, pageNumber, pageSize, cancellationToken);
    }
}
