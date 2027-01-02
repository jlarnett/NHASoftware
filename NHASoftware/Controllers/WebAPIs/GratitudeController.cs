using Microsoft.AspNetCore.Mvc;
using NHA.Website.Software.Caching;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
namespace NHA.Website.Software.Controllers.WebAPIs;

[Route("api/[controller]")]
[ApiController]
public class GratitudeController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICacheLoadingManager _cacheLoadingManager;
    private readonly INotificationPublisher _notificationPublisher;
    private readonly ILogger<GratitudeController> _logger;

    public GratitudeController(
        IUnitOfWork unitOfWork,
        ICacheLoadingManager cacheLoadingManager,
        INotificationPublisher notificationPublisher,
        ILogger<GratitudeController> logger)
    {
        _unitOfWork = unitOfWork;
        _cacheLoadingManager = cacheLoadingManager;
        _notificationPublisher = notificationPublisher;
        _logger = logger;
    }

    [HttpPost("Userlike")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LikePost([Bind("UserId, PostId", "IsDislike")] UserLikes userlike)
    {
        if (ModelState.IsValid && !UserLikeExists(userlike))
        {
            await _unitOfWork.UserLikeRepository.AddAsync(userlike);
            var rowsAltered = await _unitOfWork.CompleteAsync();

            if (rowsAltered > 0)
            {
                _cacheLoadingManager.IncrementCacheChangeCounter(CachingKeys.Posts);

                if (!userlike.IsDislike)
                {
                    await _notificationPublisher.PublishAsync(
                        notificationType: "PostLiked",
                        payload: new { UserId = userlike.UserId, PostId = userlike.PostId },
                        correlationId: HttpContext.TraceIdentifier,
                        ct: HttpContext.RequestAborted);
                }

                return new JsonResult(new { success = true });
            }
        }
        return new JsonResult(new { success = false });
    }

    [HttpPost("UserLike/Exists")]
    [ValidateAntiForgeryToken]
    public IActionResult PostLikeExists([Bind("UserId, PostId, IsDislike")] UserLikes userlike)
    {
        if (UserLikeExists(userlike))
        {
            return new JsonResult(new { success = true });
        }

        return new JsonResult(new { success = false });
    }

    [HttpDelete("UserLike")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteLike([Bind("UserId, PostId, IsDislike")] UserLikes userlike)
    {
        if (UserLikeExists(userlike))
        {
            var like = (await _unitOfWork.UserLikeRepository.FindAsync(ul =>
                ul.PostId == userlike.PostId && ul.UserId == userlike.UserId && ul.IsDislike == userlike.IsDislike)).FirstOrDefault();

            if (like != null)
            {
                _unitOfWork.UserLikeRepository.Remove(like);
                var result = await _unitOfWork.CompleteAsync();


                if (result > 0)
                {
                    _cacheLoadingManager.IncrementCacheChangeCounter(CachingKeys.Posts);
                    return new JsonResult(new { success = true });
                }

                return new JsonResult(new { success = false });
            }
        }

        return new JsonResult(new { success = false });
    }

    private bool UserLikeExists(UserLikes userlike)
    {
        return _unitOfWork.UserLikeRepository.Find(ul => ul.PostId == userlike.PostId && ul.UserId == userlike.UserId && ul.IsDislike == userlike.IsDislike).Any();
    }
}
