using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.Controllers.AnimeControllers;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Views.Anime.Vms;
using NSubstitute;

namespace NHA.Unit.Tests.AnimeControllerTests;

[TestClass]
public class AnimeListActionsTests
{
    private IUnitOfWork _unitOfWork = null!;
    private AnimeController _controller = null!;

    [TestInitialize]
    public void Setup()
    {
        _unitOfWork = Substitute.For<IUnitOfWork>();
        _controller = new AnimeController(null!, _unitOfWork, null!, null!, NullLogger<AnimeController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task LetterDetail_IncludesEachMatchingAnimeOnce(bool isEnglish)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new AnimeController(null!, _unitOfWork, null!, cache, NullLogger<AnimeController>.Instance);
        List<AnimePage> pages =
        [
            new() { Id = 1, AnimeName = "One Piece", AnimeJapaneseName = "ONE PIECE" },
            new() { Id = 2, AnimeName = "One Piece", AnimeJapaneseName = null },
            new() { Id = 3, AnimeName = "Another", AnimeJapaneseName = "Other Japanese" },
            new() { Id = 4, AnimeName = "Overture", AnimeJapaneseName = null },
            new() { Id = 5, AnimeName = "Unmatched", AnimeJapaneseName = "Unmatched" }
        ];
        _unitOfWork.AnimePageRepository.GetAllAsync(default).Returns(pages);

        var result = await controller.LetterDetail(14, isEnglish);

        var view = (ViewResult)result;
        var model = (LetterIndexViewModel)view.Model!;
        Assert.AreEqual('O', model.AlphabetLetter);
        Assert.AreEqual(isEnglish, model.IsEnglish);
        CollectionAssert.AreEqual(new[] { 3, 1, 2, 4 }, model.AnimeList.Select(anime => anime.Id).ToArray());
    }

    [TestMethod]
    public async Task MyAnimeList_ReturnsSignedInUsersAnime()
    {
        SetUser();
        List<AnimePage> anime = [new AnimePage { Id = 42, AnimeName = "Example" }];
        _unitOfWork.MyAnimeListRepository.GetAnimeForUserAsync("user-1", default).Returns(anime);

        var result = await _controller.MyAnimeList(default);

        var view = result as ViewResult;
        Assert.IsNotNull(view);
        Assert.AreSame(anime, view.Model);
        await _unitOfWork.MyAnimeListRepository.Received(1).GetAnimeForUserAsync("user-1", default);
    }

    [TestMethod]
    public async Task MyAnimeList_RequiresUserId()
    {
        var result = await _controller.MyAnimeList(default);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await _unitOfWork.MyAnimeListRepository.DidNotReceive().GetAnimeForUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddToMyAnimeList_RequiresUserId()
    {
        var result = await _controller.AddToMyAnimeList(1, default);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddToMyAnimeList_RejectsMissingAnime()
    {
        SetUser();
        _unitOfWork.AnimePageRepository.GetByIdAsync(42, default).Returns((AnimePage?)null);

        var result = await _controller.AddToMyAnimeList(42, default);

        Assert.IsInstanceOfType<NotFoundResult>(result);
        await _unitOfWork.MyAnimeListRepository.DidNotReceive().AddAsync(Arg.Any<MyAnimeList>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddToMyAnimeList_UsesSignedInOwnerAndSaves()
    {
        SetUser();
        _unitOfWork.AnimePageRepository.GetByIdAsync(42, default).Returns(new AnimePage { Id = 42 });
        _unitOfWork.CompleteAsync(default).Returns(1);

        var result = await _controller.AddToMyAnimeList(42, default);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        await _unitOfWork.MyAnimeListRepository.Received(1).AddAsync(
            Arg.Is<MyAnimeList>(item => item.OwnerId == "user-1" && item.AnimeId == 42), default);
        await _unitOfWork.Received(1).CompleteAsync(default);
    }

    [TestMethod]
    public async Task AddToMyAnimeList_ReturnsErrorWhenSaveFails()
    {
        SetUser();
        _unitOfWork.AnimePageRepository.GetByIdAsync(42, default).Returns(new AnimePage { Id = 42 });
        _unitOfWork.CompleteAsync(default).Returns(0);

        var result = await _controller.AddToMyAnimeList(42, default);

        Assert.AreEqual(StatusCodes.Status500InternalServerError, ((ObjectResult)result).StatusCode);
    }

    [TestMethod]
    public async Task GetMyAnimeList_RejectsBlankUserId()
    {
        var result = await _controller.GetMyAnimeList(" ", default);

        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
    }

    [TestMethod]
    public async Task AddToMyAnimeList_RejectsAnExistingEntry()
    {
        SetUser();
        _unitOfWork.AnimePageRepository.GetByIdAsync(42, default).Returns(new AnimePage { Id = 42 });
        _unitOfWork.MyAnimeListRepository.CountAsync(Arg.Any<Expression<Func<MyAnimeList, bool>>>(), default).Returns(1);

        var result = await _controller.AddToMyAnimeList(42, default);

        Assert.IsInstanceOfType<ConflictObjectResult>(result);
        await _unitOfWork.MyAnimeListRepository.DidNotReceive().AddAsync(Arg.Any<MyAnimeList>(), default);
    }

    [TestMethod]
    public async Task AddToMyAnimeList_ReturnsConflictIfConcurrentAddWins()
    {
        SetUser();
        _unitOfWork.AnimePageRepository.GetByIdAsync(42, default).Returns(new AnimePage { Id = 42 });
        _unitOfWork.MyAnimeListRepository.CountAsync(Arg.Any<Expression<Func<MyAnimeList, bool>>>(), default).Returns(0, 1);
        _unitOfWork.CompleteAsync(default).Returns(0);

        var result = await _controller.AddToMyAnimeList(42, default);

        Assert.IsInstanceOfType<ConflictObjectResult>(result);
    }

    [TestMethod]
    public async Task RemoveFromMyAnimeList_RemovesOnlyTheSignedInUsersMatchingEntry()
    {
        SetUser();
        var ownEntry = new MyAnimeList { OwnerId = "user-1", AnimeId = 42 };
        MyAnimeList[] entries = [ownEntry, new() { OwnerId = "other", AnimeId = 42 }, new() { OwnerId = "user-1", AnimeId = 43 }];
        _unitOfWork.MyAnimeListRepository.FindAsync(Arg.Any<Expression<Func<MyAnimeList, bool>>>(), default)
            .Returns(call => entries.Where(call.Arg<Expression<Func<MyAnimeList, bool>>>().Compile()).ToList());
        _unitOfWork.CompleteAsync(default).Returns(1);

        var result = await _controller.RemoveFromMyAnimeList(42, default);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        _unitOfWork.MyAnimeListRepository.Received(1).RemoveRange(Arg.Is<IEnumerable<MyAnimeList>>(items => items.Single() == ownEntry));
    }

    [TestMethod]
    public async Task RemoveFromMyAnimeList_RequiresUserId()
    {
        var result = await _controller.RemoveFromMyAnimeList(42, default);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    private void SetUser()
    {
        _controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "user-1")], "test"));
    }
}