using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.FeatureManagement.Mvc;
using NHA.Helpers.AlphabetSimplify;
using NHA.Website.Software.Caching;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.FeatureManagement;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Views.Game.GameVms;
using NHA.Website.Software.Views.Game.Vms;

namespace NHA.Website.Software.Controllers.GameControllers;

[FeatureGate("GameWikiEnabled")]
public class GameController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<GameController> _logger;

    public GameController(ApplicationDbContext context, IUnitOfWork unitOfWork, IMemoryCache memoryCache, ILogger<GameController> logger)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _memoryCache = memoryCache;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        //Try to get game pages from local cache
        if (!_memoryCache.TryGetValue(CachingKeys.Games, out IEnumerable<GamePage>? gamePages))
        {
            gamePages = await _unitOfWork.GamePageRepository.GetAllAsync();
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromHours(12));

            _memoryCache.Set(CachingKeys.Games, gamePages, cacheEntryOptions);
        }

        return View(new IndexViewModel()
        {
            GameList = gamePages ?? []
        });
    }

    public IActionResult Rankings()
    {
        return View("GameRankingsPage");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> MyGameList(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        var games = await _unitOfWork.MyGameListRepository.GetGamesForUserAsync(userId, cancellationToken);
        return View(games);
    }

    public async Task<IActionResult> LetterDetail(int id)
    {
        var letter = AlphabetDecipher.ConvertNumberToAlphabetLetter(id);

        //Try to get game pages from local cache
        if (!_memoryCache.TryGetValue(CachingKeys.Games, out IEnumerable<GamePage>? gamePages))
        {
            gamePages = await _unitOfWork.GamePageRepository.GetAllAsync();
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromHours(12));

            _memoryCache.Set(CachingKeys.Games, gamePages, cacheEntryOptions);
        }

        var gameList = new List<GamePage>();

        //Getting all anime that starts with specific alphabet letter
        foreach (var game in gamePages ?? [])
        {
            if (game.Name.StartsWith(letter))
            {
                gameList.Add(game);
            }
        }

        //Sorting the list by alphabetical order.
        var alphabeticallySortedGamesForLetter = gameList.OrderBy(ap => ap.Name).ToList();

        var vm = new LetterGameIndexViewModel()
        {
            AlphabetLetter = letter,
            GameList = alphabeticallySortedGamesForLetter
        };

        return View("LetterIndex", vm);
    }
    public async Task<IActionResult> GenreIndex(string genre)
    {
        //Try to get game pages from local cache
        if (!_memoryCache.TryGetValue(CachingKeys.Games, out IEnumerable<GamePage>? gamePages))
        {
            gamePages = await _unitOfWork.GamePageRepository.GetAllAsync();
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromHours(12));

            _memoryCache.Set(CachingKeys.Games, gamePages, cacheEntryOptions);
        }

        List<GamePage> gameList = [];

        //Getting all anime that starts with specific alphabet letter
        foreach (var game in gamePages ?? [])
        {
            if (game.Genres == null) continue;

            if (game.Genres.Contains(genre))
            {
                gameList.Add(game);
            }
        }

        //Sorting the list by alphabetical order.
        var alphabeticallySortedGameList = gameList.OrderBy(ap => ap.Name).ToList();

        var vm = new GenreIndexViewModel()
        {
            Genre = genre,
            GameList = alphabeticallySortedGameList
        };

        return View("GenreIndex", vm);
    }

    public async Task<IActionResult> PlatformIndex(string platform)
    {
        //Try to get game pages from local cache
        if (!_memoryCache.TryGetValue(CachingKeys.Games, out IEnumerable<GamePage>? gamePages))
        {
            gamePages = await _unitOfWork.GamePageRepository.GetAllAsync();
            var cacheEntryOptions = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromHours(12));

            _memoryCache.Set(CachingKeys.Games, gamePages, cacheEntryOptions);
        }

        List<GamePage> gameList = [];

        //Getting all anime that starts with specific alphabet letter
        foreach (var game in gamePages ?? [])
        {
            if (game.Platforms == null) continue;

            if (game.Platforms.Contains(platform))
            {
                gameList.Add(game);
            }
        }

        //Sorting the list by alphabetical order.
        var alphabeticallySortedGameList = gameList.OrderBy(ap => ap.Name).ToList();

        var vm = new PlatformIndexViewModel()
        {
            Platform = platform,
            GameList = alphabeticallySortedGameList
        };

        return View("PlatformIndex", vm);
    }

    public IActionResult GamePage(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var ap = _context.GamePages!.Find(id);

        if (ap != null)
        {
            return View("GamePageDetails", ap);
        }
        
        return NotFound();
    }

    [FeatureGate("OnlineGames")]
    public IActionResult FreeToPlayGames()
    {
        return View("FreeToPlay");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddToMyGameList(int gameId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        if (gameId <= 0)
            return BadRequest("A valid game ID is required.");

        if (await _unitOfWork.GamePageRepository.GetByIdAsync(gameId, cancellationToken) == null)
            return NotFound();

        if (await _unitOfWork.MyGameListRepository.CountAsync(item => item.OwnerId == userId && item.GameId == gameId, cancellationToken) > 0)
            return Conflict(new { message = "This game is already in your list." });

        var item = new MyGameList { OwnerId = userId, GameId = gameId };
        await _unitOfWork.MyGameListRepository.AddAsync(item, cancellationToken);
        if (await _unitOfWork.CompleteAsync(cancellationToken) <= 0)
        {
            if (await _unitOfWork.MyGameListRepository.CountAsync(entry => entry.OwnerId == userId && entry.GameId == gameId, cancellationToken) > 0)
                return Conflict(new { message = "This game is already in your list." });

            _logger.LogError("Failed to add game {GameId} to the user's game list.", gameId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Failed to save the game list entry.");
        }

        return Ok(new { item.Id, item.GameId });
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFromMyGameList(int gameId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return Unauthorized();

        if (gameId <= 0)
            return BadRequest("A valid game ID is required.");

        var items = (await _unitOfWork.MyGameListRepository.FindAsync(item => item.OwnerId == userId && item.GameId == gameId, cancellationToken)).ToList();
        if (items.Count == 0)
            return Ok(new { removed = true });

        _unitOfWork.MyGameListRepository.RemoveRange(items);
        if (await _unitOfWork.CompleteAsync(cancellationToken) <= 0)
        {
            _logger.LogError("Failed to remove game {GameId} from the user's game list.", gameId);
            return StatusCode(StatusCodes.Status500InternalServerError, "Failed to remove the game list entry.");
        }

        return Ok(new { removed = true });
    }
}
