namespace NHA.Website.Software.Services.Notifications
{
    using System.Text.Json;
    using Azure.Messaging.ServiceBus;
    using Microsoft.Extensions.Azure;

    public sealed class ServiceBusNotificationPublisher(
        IAzureClientFactory<ServiceBusSender> senderFactory, ILogger<ServiceBusNotificationPublisher> logger) : INotificationPublisher
    {
        private readonly ServiceBusSender _sender = senderFactory.CreateClient("notifications");

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public async Task PublishAsync<T>(string notificationType, T payload, string? correlationId = null,
            CancellationToken ct = default)
        {

            try
            {
                var envelope = new NotificationEnvelope<T>(
                    Type: notificationType,
                    Payload: payload,
                    CreatedAtUtc: DateTimeOffset.UtcNow,
                    CorrelationId: correlationId);

                var json = JsonSerializer.Serialize(envelope, JsonOptions);

                var message = new ServiceBusMessage(json)
                {
                    MessageId = Guid.NewGuid().ToString("N"),
                    Subject = notificationType,
                    ContentType = "application/json",
                    CorrelationId = correlationId
                };

                // Enables SQL/Correlation filters if "notifications" is a Topic
                message.ApplicationProperties["NotificationType"] = notificationType;
                await _sender.SendMessageAsync(message, ct);
            }
            catch (Exception e)
            {
                logger.LogError(e.Message);
            }
        }
    }

}
