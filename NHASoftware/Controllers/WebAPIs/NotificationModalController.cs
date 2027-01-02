using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Services.FriendSystem;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;

namespace NHA.Website.Software.Controllers.WebAPIs;

[Authorize]
[Route("api/notification-modal")]
public class NotificationModalController(IFriendSystem friendSystem, IUnitOfWork unitOfWork, IPostBuilder postBuilder, ILogger<NotificationModalController> logger) : Controller
{
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Content(CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var requests = await friendSystem.GetPendingFriendRequestsAsync(userId);
        var notifications = await unitOfWork.NotificationsRepository.GetForRecipientAsync(userId, cancellationToken);
        return PartialView("~/Views/Shared/Navigation/_NotificationModalContent.cshtml", (requests, notifications));
    }

    [HttpGet("{id:int}/post")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Post(int id, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var notification = await unitOfWork.NotificationsRepository.GetByIdAsync(id, cancellationToken);
        if (notification?.RecipientUserId != userId || notification.NotificationType is not ("PostLiked" or "PostCommented" or "PostTagged"))
            return NotFound();

        int postId;
        try
        {
            using var document = JsonDocument.Parse(notification.Data ?? "null");
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("postId", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out postId) || postId <= 0)
                return NotFound();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Invalid post data for notification {NotificationId}", id);
            return NotFound();
        }

        var target = await unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(postId, cancellationToken);
        if (target == null || target.IsDeletedFlag || target.User == null || (target.ParentPostId.HasValue && target.IsHiddenFromUserProfile))
            return NotFound();

        var parent = target.ParentPostId.HasValue
            ? await unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(target.ParentPostId.Value, cancellationToken)
            : target;
        if (parent == null || parent.IsDeletedFlag || parent.User == null || (parent.ParentPostId.HasValue && parent.IsHiddenFromUserProfile))
            return NotFound();

        var comments = await postBuilder.FindPostChildren(parent.Id, cancellationToken);
        var post = new PostDTO { Id = parent.Id, Summary = parent.Summary, User = parent.User, UserId = parent.UserId, CreationDate = parent.CreationDate };
        var mediaIds = await unitOfWork.PostImageRepository.GetPostIdsWithImagesAsync(
            comments.Select(comment => comment.Id).Append(post.Id).OfType<int>(), cancellationToken);
        post.HasMediaAttached = post.Id.HasValue && mediaIds.Contains(post.Id.Value);
        foreach (var comment in comments)
            comment.HasMediaAttached = comment.Id.HasValue && mediaIds.Contains(comment.Id.Value);

        return PartialView("~/Views/Shared/Navigation/_NotificationPost.cshtml", (post, comments, target.Id));
    }
}
