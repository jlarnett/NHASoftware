using NHA.Website.Software.Entities.Session;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.SessionHistory;
public interface ISessionHistoryRepository : IGenericRepository<SessionHistoryEvent>
{
    Task<List<SessionHistoryEvent>> GetSortedSessionActivityForUserAsync(string userId, CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastSessionActivityForUserAsync(string userId, CancellationToken cancellationToken = default);
    Task<Dictionary<string, DateTime?>> GetLastSessionActivityForUsersAsync(IEnumerable<string> userIds, CancellationToken cancellationToken = default);
}
