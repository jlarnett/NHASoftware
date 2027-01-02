using System.Linq.Expressions;
using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.Caching;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.CookieMonster;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NSubstitute;

namespace NHA.Unit.Tests.PostBuilderTests;

[TestClass]
public class PostBuilderCacheTests
{
    private IUnitOfWork _unitOfWork = null!;
    private ICookieMonster _cookies = null!;
    private MemoryCache _cache = null!;
    private CacheLoadingManager _cacheManager = null!;
    private PostBuilder _builder = null!;
    private UserManager<ApplicationUser> _userManager = null!;
    private HttpContextAccessor _context = null!;
    private List<Post> _posts = null!;
    private List<HiddenPost> _hidden = null!;
    private List<UserLikes> _likes = null!;

    [TestInitialize]
    public void Setup()
    {
        _unitOfWork = Substitute.For<IUnitOfWork>();
        _cookies = Substitute.For<ICookieMonster>();
        _cache = new MemoryCache(new MemoryCacheOptions());
        _cacheManager = new CacheLoadingManager(NullLogger<CacheLoadingManager>.Instance);
        _posts = Enumerable.Range(1, 6).Select(id => new Post { Id = id, Summary = $"Post {id}" }).ToList();
        _hidden = [];
        _likes = [];
        _cookies.TryRetrieveCookie(CookieKeys.Session).Returns("session-a");
        _unitOfWork.HiddenPostRepository.FindAsync(Arg.Any<Expression<Func<HiddenPost, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IEnumerable<HiddenPost>>(_hidden.Where(call.Arg<Expression<Func<HiddenPost, bool>>>().Compile()).ToList()));
        _unitOfWork.PostRepository.GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_posts.Skip((call.ArgAt<int>(1) - 1) * call.ArgAt<int>(2)).Take(call.ArgAt<int>(2)).ToList()));
        _unitOfWork.PostRepository.GetCommentCountsByParentPostIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new Dictionary<int, int>()));
        _unitOfWork.PostImageRepository.GetPostIdsWithImagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new HashSet<int>()));
        _unitOfWork.UserLikeRepository.GetByPostIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_likes.Where(like => call.ArgAt<IEnumerable<int>>(0).Contains(like.PostId)).ToList()));
        var mapper = Substitute.For<IMapper>();
        mapper.Map<Post, PostDTO>(Arg.Any<Post>()).Returns(call => new PostDTO { Id = call.Arg<Post>().Id, Summary = call.Arg<Post>().Summary });
        _userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        _context = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        _builder = new PostBuilder(_cacheManager, _cache, _unitOfWork, mapper, _userManager, _context, _cookies);
    }

    [TestCleanup]
    public void Cleanup() => _cache.Dispose();

    [TestMethod]
    public async Task DifferentSessionsSharePagesButFilterTheirOwnHiddenPosts()
    {
        _hidden.Add(new HiddenPost { SessionId = "session-a", PostId = 1 });
        var first = await _builder.RetrieveParentPosts(1, 2);
        _cookies.TryRetrieveCookie(CookieKeys.Session).Returns("session-b");
        var second = await _builder.RetrieveParentPosts(1, 2);
        _cookies.TryRetrieveCookie(CookieKeys.Session).Returns("session-a");
        var next = await _builder.RetrieveParentPosts(2, 2);

        CollectionAssert.AreEqual(new int?[] { 2, 3 }, first.Select(post => post.Id).ToArray());
        CollectionAssert.AreEqual(new int?[] { 1, 2 }, second.Select(post => post.Id).ToArray());
        CollectionAssert.AreEqual(new int?[] { 4, 5 }, next.Select(post => post.Id).ToArray());
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 2, 2, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task HiddenWholePageDoesNotEndFeedAndChangesAreAppliedWithoutReloadingCache()
    {
        _hidden.AddRange([new HiddenPost { SessionId = "session-a", PostId = 1 }, new HiddenPost { SessionId = "session-a", PostId = 2 }]);
        var first = await _builder.RetrieveParentPosts(1, 2);
        _hidden.Clear();
        var afterUnhide = await _builder.RetrieveParentPosts(1, 2);

        CollectionAssert.AreEqual(new int?[] { 3, 4 }, first.Select(post => post.Id).ToArray());
        CollectionAssert.AreEqual(new int?[] { 1, 2 }, afterUnhide.Select(post => post.Id).ToArray());
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task MissingSessionStillFiltersExistingEmptySessionHiddenPosts()
    {
        _cookies.TryRetrieveCookie(CookieKeys.Session).Returns(string.Empty);
        _hidden.Add(new HiddenPost { SessionId = string.Empty, PostId = 1 });

        var result = await _builder.RetrieveParentPosts(1, 2);

        CollectionAssert.AreEqual(new int?[] { 2, 3 }, result.Select(post => post.Id).ToArray());
    }

    [TestMethod]
    public async Task CachedPagesRequeryReactionsAndDoNotMutatePriorResponses()
    {
        var first = await _builder.RetrieveParentPosts(1, 2);
        _likes.Add(new UserLikes { PostId = 1, UserId = "user" });
        var second = await _builder.RetrieveParentPosts(1, 2);

        Assert.AreEqual(0, first[0].LikeCount);
        Assert.AreEqual(1, second[0].LikeCount);
        Assert.IsFalse(second[0].UserLikedPost);
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
        await _unitOfWork.UserLikeRepository.Received(2).GetByPostIdsAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SharedPageDoesNotLeakPersonalReactions()
    {
        _likes.Add(new UserLikes { PostId = 1, UserId = "user-a" });
        _userManager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns("user-a");
        var first = await _builder.RetrieveParentPosts(1, 2);
        _userManager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns("user-b");
        var second = await _builder.RetrieveParentPosts(1, 2);

        Assert.IsTrue(first[0].UserLikedPost);
        Assert.IsFalse(second[0].UserLikedPost);
        Assert.AreEqual(1, second[0].LikeCount);
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task ConcurrentCacheMissesLoadThePageOnce()
    {
        var pending = new TaskCompletionSource<List<Post>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _unitOfWork.PostRepository.GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>())
            .Returns(_ => pending.Task);

        var first = _builder.RetrieveParentPosts(1, 2);
        var second = _builder.RetrieveParentPosts(1, 2);
        pending.SetResult(_posts.Take(2).ToList());
        var results = await Task.WhenAll(first, second);

        Assert.AreEqual(2, results[0].Count);
        Assert.AreEqual(2, results[1].Count);
        await _unitOfWork.PostRepository.Received(1).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task CommentsAreLoadedWithoutReadingEveryPost()
    {
        _unitOfWork.PostRepository.GetChildPostsWithIncludesAsync(1, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<Post> { new() { Id = 7, ParentPostId = 1, Summary = "Comment" } }));

        var comments = await _builder.FindPostChildren(1);

        Assert.AreEqual(7, comments.Single().Id);
        await _unitOfWork.PostRepository.DidNotReceive().GetAllPostsWithIncludesAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task InvalidationRefreshesEveryCachedPage()
    {
        await _builder.RetrieveParentPosts(1, 2);
        await _builder.RetrieveParentPosts(2, 2);
        _posts[0].Summary = "Updated";
        _posts[2].Summary = "Updated page 2";
        _cacheManager.IncrementCacheChangeCounter(CachingKeys.Posts);
        var first = await _builder.RetrieveParentPosts(1, 2);
        var second = await _builder.RetrieveParentPosts(2, 2);

        Assert.AreEqual("Updated", first[0].Summary);
        Assert.AreEqual("Updated page 2", second[0].Summary);
        await _unitOfWork.PostRepository.Received(2).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 1, 2, Arg.Any<CancellationToken>());
        await _unitOfWork.PostRepository.Received(2).GetParentPostsWithIncludesAsync(Arg.Any<IEnumerable<int>>(), 2, 2, Arg.Any<CancellationToken>());
    }
}
