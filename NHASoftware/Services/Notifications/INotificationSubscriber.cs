namespace NHA.Website.Software.Services.Notifications
{
    public interface INotificationSubscriber
    {
        Task ReadAsync(CancellationToken ct = default);
    }
}
