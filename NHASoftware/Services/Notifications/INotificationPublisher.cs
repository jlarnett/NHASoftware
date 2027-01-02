namespace NHA.Website.Software.Services.Notifications
{
    public interface INotificationPublisher
    {
        Task PublishAsync<T>(
            string notificationType,
            T payload,
            string? correlationId = null,
            CancellationToken ct = default);
    }
}
