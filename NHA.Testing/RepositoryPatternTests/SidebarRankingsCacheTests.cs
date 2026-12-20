using Microsoft.Extensions.Caching.Memory;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Sponsors;
using NSubstitute;

namespace NHA.Unit.Tests.RepositoryPatternTests;

[TestClass]
public class SidebarRankingsCacheTests
{
    [TestMethod]
    public async Task Rankings_AreSharedAcrossRequestsAndKeptSeparate()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var firstUnitOfWork = Substitute.For<IUnitOfWork>();
        var secondUnitOfWork = Substitute.For<IUnitOfWork>();
        List<AnimePage> anime = [new AnimePage { Id = 1 }];
        List<GamePage> games = [new GamePage { Id = 2 }];
        firstUnitOfWork.AnimePageRepository.GetTopTenAsync(default).Returns(anime);
        firstUnitOfWork.GamePageRepository.GetTopTenAsync(default).Returns(games);
        var firstRequest = new SidebarRankingsCache(cache, firstUnitOfWork);
        var secondRequest = new SidebarRankingsCache(cache, secondUnitOfWork);

        Assert.AreSame(anime, await firstRequest.GetAnimeAsync(default));
        Assert.AreSame(games, await firstRequest.GetGamesAsync(default));
        Assert.AreSame(anime, await secondRequest.GetAnimeAsync(default));
        Assert.AreSame(games, await secondRequest.GetGamesAsync(default));
        await secondUnitOfWork.AnimePageRepository.DidNotReceive().GetTopTenAsync(Arg.Any<CancellationToken>());
        await secondUnitOfWork.GamePageRepository.DidNotReceive().GetTopTenAsync(Arg.Any<CancellationToken>());

        cache.Compact(1);
        await firstRequest.GetAnimeAsync(default);
        await firstRequest.GetGamesAsync(default);
        await firstUnitOfWork.AnimePageRepository.Received(2).GetTopTenAsync(default);
        await firstUnitOfWork.GamePageRepository.Received(2).GetTopTenAsync(default);
    }

    [TestMethod]
    public async Task FailedQuery_IsNotCached()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.AnimePageRepository.GetTopTenAsync(default)
            .Returns(_ => Task.FromException<List<AnimePage>>(new InvalidOperationException()),
                _ => Task.FromResult(new List<AnimePage> { new() { Id = 1 } }));
        var rankings = new SidebarRankingsCache(cache, unitOfWork);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => rankings.GetAnimeAsync(default));
        Assert.AreEqual(1, (await rankings.GetAnimeAsync(default)).Count);
        await unitOfWork.AnimePageRepository.Received(2).GetTopTenAsync(default);
    }
}