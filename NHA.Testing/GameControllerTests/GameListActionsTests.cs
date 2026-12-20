using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.Controllers.GameControllers;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NSubstitute;

namespace NHA.Unit.Tests.GameControllerTests;

[TestClass]
public class GameListActionsTests
{
    private IUnitOfWork _unitOfWork = null!;
    private GameController _controller = null!;

    [TestInitialize]
    public void Setup()
    {
        _unitOfWork = Substitute.For<IUnitOfWork>();
        _controller = new GameController(null!, _unitOfWork, null!, NullLogger<GameController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [TestMethod]
    public async Task MyGameList_ReturnsSignedInUsersGames()
    {
        SetUser();
        List<GamePage> games = [new GamePage { Id = 42, Name = "Example" }];
        _unitOfWork.MyGameListRepository.GetGamesForUserAsync("user-1", default).Returns(games);

        var result = await _controller.MyGameList(default);

        var view = result as ViewResult;
        Assert.IsNotNull(view);
        Assert.AreSame(games, view.Model);
        await _unitOfWork.MyGameListRepository.Received(1).GetGamesForUserAsync("user-1", default);
    }

    [TestMethod]
    public async Task MyGameList_RequiresUserId()
    {
        var result = await _controller.MyGameList(default);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await _unitOfWork.MyGameListRepository.DidNotReceive().GetGamesForUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddToMyGameList_RequiresUserId()
    {
        var result = await _controller.AddToMyGameList(42, default);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task AddToMyGameList_RejectsMissingGame()
    {
        SetUser();
        _unitOfWork.GamePageRepository.GetByIdAsync(42, default).Returns((GamePage?)null);

        var result = await _controller.AddToMyGameList(42, default);

        Assert.IsInstanceOfType<NotFoundResult>(result);
        await _unitOfWork.MyGameListRepository.DidNotReceive().AddAsync(Arg.Any<MyGameList>(), default);
    }

    [TestMethod]
    public async Task AddToMyGameList_UsesSignedInOwnerAndSaves()
    {
        SetUser();
        _unitOfWork.GamePageRepository.GetByIdAsync(42, default).Returns(new GamePage { Id = 42 });
        _unitOfWork.CompleteAsync(default).Returns(1);

        var result = await _controller.AddToMyGameList(42, default);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        await _unitOfWork.MyGameListRepository.Received(1).AddAsync(
            Arg.Is<MyGameList>(item => item.OwnerId == "user-1" && item.GameId == 42), default);
        await _unitOfWork.Received(1).CompleteAsync(default);
    }

    [TestMethod]
    public async Task AddToMyGameList_ReturnsConflictIfConcurrentAddWins()
    {
        SetUser();
        _unitOfWork.GamePageRepository.GetByIdAsync(42, default).Returns(new GamePage { Id = 42 });
        _unitOfWork.MyGameListRepository.CountAsync(Arg.Any<Expression<Func<MyGameList, bool>>>(), default).Returns(0, 1);
        _unitOfWork.CompleteAsync(default).Returns(0);

        var result = await _controller.AddToMyGameList(42, default);

        Assert.IsInstanceOfType<ConflictObjectResult>(result);
    }

    [TestMethod]
    public async Task RemoveFromMyGameList_RemovesOnlyTheSignedInUsersMatchingEntry()
    {
        SetUser();
        var ownEntry = new MyGameList { OwnerId = "user-1", GameId = 42 };
        MyGameList[] entries = [ownEntry, new() { OwnerId = "other", GameId = 42 }, new() { OwnerId = "user-1", GameId = 43 }];
        _unitOfWork.MyGameListRepository.FindAsync(Arg.Any<Expression<Func<MyGameList, bool>>>(), default)
            .Returns(call => entries.Where(call.Arg<Expression<Func<MyGameList, bool>>>().Compile()).ToList());
        _unitOfWork.CompleteAsync(default).Returns(1);

        var result = await _controller.RemoveFromMyGameList(42, default);

        Assert.IsInstanceOfType<OkObjectResult>(result);
        _unitOfWork.MyGameListRepository.Received(1).RemoveRange(Arg.Is<IEnumerable<MyGameList>>(items => items.Single() == ownEntry));
    }

    [TestMethod]
    public async Task RemoveFromMyGameList_ReturnsErrorWhenSaveFails()
    {
        SetUser();
        _unitOfWork.MyGameListRepository.FindAsync(Arg.Any<Expression<Func<MyGameList, bool>>>(), default)
            .Returns(new[] { new MyGameList { OwnerId = "user-1", GameId = 42 } });
        _unitOfWork.CompleteAsync(default).Returns(0);

        var result = await _controller.RemoveFromMyGameList(42, default);

        Assert.AreEqual(StatusCodes.Status500InternalServerError, ((ObjectResult)result).StatusCode);
    }

    private void SetUser()
    {
        _controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "user-1")], "test"));
    }
}