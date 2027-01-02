using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.notifications;
public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<List<Notification>> GetForRecipientAsync(string recipientUserId, CancellationToken cancellationToken = default);
}
