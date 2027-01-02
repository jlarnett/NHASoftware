namespace NHA.Website.Software.Services.Notifications
{
    public record NotificationEnvelope<T>(
        string Type,
        T Payload,
        DateTimeOffset CreatedAtUtc,
        string? CorrelationId = null);

}
