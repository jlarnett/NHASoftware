using Microsoft.EntityFrameworkCore;
using NHA.Website.Software.DBContext;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Services.notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Notifications;
public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(ApplicationDbContext context) : base(context)
    {

    }

    public Task<List<Notification>> GetForRecipientAsync(string recipientUserId, CancellationToken cancellationToken = default)
    {
        return _context.Notifications
            .AsNoTracking()
            .Where(notification => notification.RecipientUserId == recipientUserId)
            .Include(notification => notification.ActorUser)
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .ThenByDescending(notification => notification.Id)
            .ToListAsync(cancellationToken);
    }
}
