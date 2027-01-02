using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Controllers.WebAPIs;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class NotificationsController(IUnitOfWork unitOfWork) : ControllerBase
{
    [HttpPost("{id}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkNotificationAsRead(int id, CancellationToken cancellationToken)
    {
        var notification = await unitOfWork.NotificationsRepository.GetByIdAsync(id, cancellationToken);

        if (notification is null || notification.RecipientUserId != User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            return NotFound();
        }

        if (notification.ReadAtUtc == DateTime.MinValue)
        {
            notification.ReadAtUtc = DateTime.UtcNow;
            await unitOfWork.CompleteAsync(cancellationToken);
        }

        return NoContent();
    }

    [HttpDelete("{id}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteNotification(int id, CancellationToken cancellationToken)
    {
        var notification = await unitOfWork.NotificationsRepository.GetByIdAsync(id, cancellationToken);

        // Another user's notification is reported as missing so ids can't be probed
        if (notification is null || notification.RecipientUserId != User.FindFirstValue(ClaimTypes.NameIdentifier))
        {
            return NotFound();
        }

        unitOfWork.NotificationsRepository.Remove(notification);
        await unitOfWork.CompleteAsync(cancellationToken);

        return NoContent();
    }
}
