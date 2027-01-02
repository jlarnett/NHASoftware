using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Services.Anime;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NSubstitute;

namespace NHA.Unit.Tests.AnimeLeecherTests;

[TestClass]
public class AnimeLeecherTests
{
    [TestMethod]
    public void AnimeResponse_DeserializesDocumentedDetailsAndPartialDates()
    {
        const string json = """
            {"pagination":{"has_next_page":false,"last_visible_page":1},"data":[{
              "mal_id":21,"title":"One Piece","title_english":"One Piece","approved":true,
              "titles":[{"type":"Default","title":"One Piece"}],"title_synonyms":["OP"],
              "type":"TV","source":"Manga","airing":true,"aired":{"from":"1999-10","prop":{"from":{"year":1999,"month":10}}},
              "images":{"webp":{"large_image_url":"webp"}},"trailer":{"youtube_id":"abc","views":3000000000,"region_restriction":{"allowed":["US"]}},
              "genres":[{"mal_id":1,"name":"Action","type":"anime","url":"https://example.test"}],
              "themes":[{"mal_id":2,"name":"Theme"}],"broadcast":{"day":"Sundays"},"year":1999
            }]}
            """;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var response = JsonSerializer.Deserialize<TenraiPage<TenraiAnime>>(json, options)!;
        var anime = response.Data!.Single();
        Assert.AreEqual(21, anime.MalId);
        Assert.AreEqual("1999-10", anime.Aired!.From);
        Assert.AreEqual(10, anime.Aired.Prop!.From!.Month);
        Assert.AreEqual("webp", anime.Images!.Webp!.LargeImageUrl);
        Assert.AreEqual(3000000000L, anime.Trailer!.Views);
        Assert.AreEqual("US", anime.Trailer.RegionRestriction!.Allowed!.Single());
        Assert.AreEqual("Action", anime.Genres.Single().Name);
        Assert.AreEqual("Theme", anime.Themes.Single().Name);
        Assert.AreEqual("Sundays", anime.Broadcast!.Day);
    }

    [TestMethod]
    public async Task Import_UsesIdsAndAllPagesWithoutDuplicatingAnimeOrEpisodes()
    {
        var pages = new List<AnimePage>
        {
            new() { Id = 7, AnimeName = "One Piece", AnimeEnglishName = "One Piece", AnimeJapaneseName = "ONE PIECE" }
        };
        var episodes = new List<AnimeEpisode> { new() { Id = 1, AnimePageId = 7, EpisodeNumber = 1, EpisodeName = "Old title" } };
        var unit = CreateUnitOfWork(pages, episodes);
        var handler = new StubHandler(request => request.RequestUri!.PathAndQuery switch
        {
            "/v1/anime?page=1&limit=100&order_by=mal_id&sort=asc" => """
                {"pagination":{"has_next_page":true},"data":[{"mal_id":21,"title":"One Piece","title_english":"One Piece","title_japanese":"ONE PIECE"}]}
                """,
            "/v1/anime?page=2&limit=100&order_by=mal_id&sort=asc" => """
                {"pagination":{"has_next_page":false},"data":[{"mal_id":459,"title":"One Piece Movie 01","title_english":"One Piece: The Movie","title_japanese":"ONE PIECE"},{"mal_id":21,"title":"One Piece"}]}
                """,
            "/v1/anime/21/streaming" or "/v1/anime/459/streaming" => """{"data":[]}""",
            "/v1/anime/21/episodes?page=1" => """
                {"pagination":{"has_next_page":true},"data":[{"mal_id":1,"title":"New title"}]}
                """,
            "/v1/anime/21/episodes?page=2" => """
                {"pagination":{"has_next_page":false},"data":[{"mal_id":2,"title":"Second","filler":true}]}
                """,
            "/v1/anime/459/episodes?page=1" => """{"pagination":{"has_next_page":false},"data":[]}""",
            var url => throw new InvalidOperationException($"Unexpected request: {url}")
        });
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await importer.LoadExternalAnime();
        await importer.LoadExternalAnime();

        Assert.AreEqual(2, pages.Count);
        Assert.AreEqual(21, pages.Single(page => page.Id == 7).MalId);
        Assert.AreEqual("One Piece: The Movie", pages.Single(page => page.MalId == 459).AnimeName);
        Assert.AreEqual(2, episodes.Count);
        Assert.AreEqual("Old title", episodes.Single(episode => episode.EpisodeNumber == 1).EpisodeName);
        Assert.IsTrue(episodes.Single(episode => episode.EpisodeNumber == 2).EpisodeContainsFiller);
        Assert.AreEqual(2, handler.Requests.Count(url => url.Contains("/21/episodes?page=2")));
    }

    [TestMethod]
    public async Task Import_PreservesExistingMetadataAndDoesNotReportChanges()
    {
        var page = new AnimePage
        {
            Id = 7, MalId = 21, AnimeName = "Custom name", AnimeEnglishName = "Custom English",
            AnimeJapaneseName = "Custom Japanese", AnimeSummary = "Custom summary", AnimeBackground = "Custom background",
            AnimeImageUrl = "custom image", AnimeStatus = "Custom status", AnimeJikanScore = 8,
            AnimeGenres = "Custom genre", TrailerUrl = "custom trailer", EpisodeCount = 1,
            Platforms = "Custom platform", Type = "Custom type", EpisodeDuration = "Custom duration", Rating = "Custom rating"
        };
        var unit = CreateUnitOfWork([page], []);
        unit.CompleteAsync(default).Returns(0);
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/v1/anime" => """
                {"pagination":{"has_next_page":false},"data":[{"mal_id":21,"title":"API name","synopsis":"API summary","background":null,"episodes":12,"type":"TV","duration":"24 min","rating":"PG","score":9}]}
                """,
            "/v1/anime/21/streaming" => """{"data":[{"name":"API platform"}]}""",
            "/v1/anime/21/episodes" => """{"pagination":{"has_next_page":false},"data":[]}""",
            var url => throw new InvalidOperationException($"Unexpected request: {url}")
        });
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await importer.LoadExternalAnime();

        Assert.AreEqual("Custom name", page.AnimeName);
        Assert.AreEqual("Custom English", page.AnimeEnglishName);
        Assert.AreEqual("Custom Japanese", page.AnimeJapaneseName);
        Assert.AreEqual("Custom summary", page.AnimeSummary);
        Assert.AreEqual("Custom background", page.AnimeBackground);
        Assert.AreEqual("custom image", page.AnimeImageUrl);
        Assert.AreEqual("Custom status", page.AnimeStatus);
        Assert.AreEqual(8, page.AnimeJikanScore);
        Assert.AreEqual("Custom genre", page.AnimeGenres);
        Assert.AreEqual("custom trailer", page.TrailerUrl);
        Assert.AreEqual(1, page.EpisodeCount);
        Assert.AreEqual("Custom platform", page.Platforms);
        Assert.AreEqual("Custom type", page.Type);
        Assert.AreEqual("Custom duration", page.EpisodeDuration);
        Assert.AreEqual("Custom rating", page.Rating);
    }

    [TestMethod]
    public async Task Import_FillsMissingMetadataAndInitializesNewPages()
    {
        var existing = new AnimePage { Id = 7, MalId = 21, AnimeName = "Existing", AnimeJikanScore = null, EpisodeCount = 0 };
        var pages = new List<AnimePage> { existing };
        var unit = CreateUnitOfWork(pages, []);
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/v1/anime" => """
                {"pagination":{"has_next_page":false},"data":[
                  {"mal_id":21,"title":"API name","synopsis":"API summary","background":"API background","episodes":12,"type":"TV","duration":"24 min","rating":"PG","score":8},
                  {"mal_id":22,"title":"New anime","synopsis":"New summary","episodes":24,"rating":"PG-13"}]}
                """,
            "/v1/anime/21/streaming" or "/v1/anime/22/streaming" => """{"data":[]}""",
            "/v1/anime/21/episodes" or "/v1/anime/22/episodes" => """{"pagination":{"has_next_page":false},"data":[]}""",
            var url => throw new InvalidOperationException($"Unexpected request: {url}")
        });
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await importer.LoadExternalAnime();

        Assert.AreEqual("Existing", existing.AnimeName);
        Assert.AreEqual("API summary", existing.AnimeSummary);
        Assert.AreEqual("API background", existing.AnimeBackground);
        Assert.AreEqual(12, existing.EpisodeCount);
        Assert.AreEqual(8, existing.AnimeJikanScore);
        Assert.AreEqual("TV", existing.Type);
        Assert.AreEqual("24 min", existing.EpisodeDuration);
        Assert.AreEqual("PG", existing.Rating);
        var added = pages.Single(page => page.MalId == 22);
        Assert.AreEqual("New summary", added.AnimeSummary);
        Assert.AreEqual(24, added.EpisodeCount);
        Assert.AreEqual("PG-13", added.Rating);
    }

    [TestMethod]
    public async Task Import_PreservesZeroEpisodeNumber()
    {
        var unit = CreateUnitOfWork([], []);
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/v1/anime" => """
                {"pagination":{"has_next_page":false},"data":[{"mal_id":68,"title":"Black Cat","title_english":"Black Cat"}]}
                """,
            "/v1/anime/68/streaming" => """{"data":[]}""",
            "/v1/anime/68/episodes" => """
                {"pagination":{"has_next_page":false},"data":[{"mal_id":0,"title":"The Solitary Cat","filler":false},{"mal_id":1,"title":"The Solitary Cat","filler":false}]}
                """,
            var url => throw new InvalidOperationException($"Unexpected request: {url}")
        });
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await importer.LoadExternalAnime();

        var pages = await unit.AnimePageRepository.GetAllAsync();
        var episodes = await unit.AnimeEpisodeRepository.GetAllAsync();
        Assert.AreEqual(1, pages.Count());
        Assert.AreEqual(2, episodes.Count());
        Assert.IsTrue(episodes.Any(episode => episode.EpisodeNumber == 0));
        Assert.IsTrue(episodes.Any(episode => episode.EpisodeNumber == 1));
    }

    [TestMethod]
    public async Task Import_SkipsAmbiguousLegacyMatches()
    {
        var pages = new List<AnimePage>
        {
            new() { Id = 1, AnimeName = "One Piece", AnimeJapaneseName = "ONE PIECE" },
            new() { Id = 2, AnimeName = "Another release", AnimeJapaneseName = "ONE PIECE" }
        };
        var unit = CreateUnitOfWork(pages, []);
        var handler = new StubHandler(_ => """
            {"pagination":{"has_next_page":false},"data":[{"mal_id":21,"title":"One Piece","title_japanese":"ONE PIECE"}]}
            """);
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await importer.LoadExternalAnime();

        Assert.AreEqual(2, pages.Count);
        Assert.IsTrue(pages.All(page => page.MalId is null));
        Assert.AreEqual(1, handler.Requests.Count);
    }

    [TestMethod]
    public async Task Import_RejectsMissingPaginationFlag()
    {
        var unit = CreateUnitOfWork([], []);
        var handler = new StubHandler(_ => """{"pagination":{},"data":[]}""");
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => importer.LoadExternalAnime());
        await unit.DidNotReceive().CompleteAsync(default);
    }

    [TestMethod]
    public async Task Import_ReportsFailedSave()
    {
        var unit = CreateUnitOfWork([], []);
        unit.CompleteAsync(default).Returns(0);
        var handler = new StubHandler(request => request.RequestUri!.AbsolutePath switch
        {
            "/v1/anime" => """{"pagination":{"has_next_page":false},"data":[{"mal_id":21,"title":"One Piece"}]}""",
            "/v1/anime/21/streaming" => """{"data":[]}""",
            "/v1/anime/21/episodes" => """{"pagination":{"has_next_page":false},"data":[]}""",
            var url => throw new InvalidOperationException($"Unexpected request: {url}")
        });
        var importer = new AnimeLeecher(unit, NullLogger<AnimeLeecher>.Instance, new HttpClient(handler));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => importer.LoadExternalAnime());
    }

    private static IUnitOfWork CreateUnitOfWork(List<AnimePage> pages, List<AnimeEpisode> episodes)
    {
        var unit = Substitute.For<IUnitOfWork>();
        unit.AnimePageRepository.GetAllAsync(default).Returns(_ => Task.FromResult<IEnumerable<AnimePage>>(pages));
        unit.AnimeEpisodeRepository.GetAllAsync(default).Returns(_ => Task.FromResult<IEnumerable<AnimeEpisode>>(episodes));
        unit.AnimePageRepository.AddAsync(Arg.Any<AnimePage>(), default).Returns(call =>
        {
            pages.Add(call.Arg<AnimePage>());
            return Task.CompletedTask;
        });
        unit.AnimeEpisodeRepository.AddAsync(Arg.Any<AnimeEpisode>(), default).Returns(call =>
        {
            episodes.Add(call.Arg<AnimeEpisode>());
            return Task.CompletedTask;
        });
        unit.CompleteAsync(default).Returns(_ =>
        {
            foreach (var page in pages.Where(page => page.Id == 0)) page.Id = 100 + pages.IndexOf(page);
            foreach (var episode in episodes.Where(episode => episode.AnimePage is not null)) episode.AnimePageId = episode.AnimePage!.Id;
            return Task.FromResult(1);
        });
        return unit;
    }

    private sealed class StubHandler(Func<HttpRequestMessage, string> response) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response(request), Encoding.UTF8, "application/json")
            });
        }
    }
}
