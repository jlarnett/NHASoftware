using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Unit.Tests.RepositoryPatternTests;

[TestClass]
public class ListRepositoryTests
{
    [TestMethod]
    public void ListEntities_RequireUniqueOwnerAndTitle()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=RepositoryTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        using var context = new ApplicationDbContext(options);

        var animeIndexes = context.Model.FindEntityType(typeof(MyAnimeList))!.GetIndexes();
        var gameIndexes = context.Model.FindEntityType(typeof(MyGameList))!.GetIndexes();

        Assert.IsTrue(animeIndexes.Any(index => index.IsUnique && index.Properties.Select(property => property.Name).SequenceEqual(["OwnerId", "AnimeId"])));
        Assert.IsTrue(gameIndexes.Any(index => index.IsUnique && index.Properties.Select(property => property.Name).SequenceEqual(["OwnerId", "GameId"])));
    }

    [TestMethod]
    public async Task ListRepositories_AddEntitiesToSharedContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer("Server=localhost;Database=RepositoryTests;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        await using var context = new ApplicationDbContext(options);
        IUnitOfWork unitOfWork = new UnitOfWork(context, NullLogger<UnitOfWork>.Instance);
        var anime = new MyAnimeList { OwnerId = "owner", AnimeId = 1 };
        var game = new MyGameList { OwnerId = "owner", GameId = 2 };

        await unitOfWork.MyAnimeListRepository.AddAsync(anime);
        await unitOfWork.MyGameListRepository.AddAsync(game);

        Assert.AreEqual(EntityState.Added, context.Entry(anime).State);
        Assert.AreEqual(EntityState.Added, context.Entry(game).State);
    }
}