using Azure.Messaging.ServiceBus;
using Hangfire;
using Microsoft.Extensions.Azure;
using System.Text.Json;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Notifications
{
    public sealed class ServiceBusNotificationSubscriber(
        IAzureClientFactory<ServiceBusReceiver> receiverFactory,
        ILogger<ServiceBusNotificationSubscriber> logger,
        IUnitOfWork unitOfWork) : INotificationSubscriber
    {
        private readonly ServiceBusReceiver _receiver = receiverFactory.CreateClient("notifications");

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        [DisableConcurrentExecution(timeoutInSeconds: 300)]
        public async Task ReadAsync(CancellationToken ct = default)
        {
            while (!ct.IsCancellationRequested)
            {
                // Short maxWaitTime ensures the job exits quickly when the queue is empty
                IReadOnlyList<ServiceBusReceivedMessage> messages = await _receiver.ReceiveMessagesAsync(
                    maxMessages: 10,
                    maxWaitTime: TimeSpan.FromSeconds(2),
                    cancellationToken: ct);

                if (messages.Count == 0)
                {
                    break;
                }

                foreach (var message in messages)
                {
                    try
                    {
                        logger.LogInformation("Processing message {MessageId}: {Body}",
                            message.MessageId, message.Body.ToString());

                        var envelope = JsonSerializer.Deserialize<NotificationEnvelope<JsonElement>>(
                                           message.Body.ToString(), JsonOptions)
                                       ?? throw new JsonException("Empty notification.");

                        Notification? notification = envelope.Type switch
                        {
                            "PostLiked" => await BuildPostLikedAsync(envelope, ct),
                            "PostCommented" => await BuildPostCommentedAsync(envelope, ct),
                            "PostTagged" => BuildPostTagged(envelope),
                            "AcceptFriendRequest" => BuildAcceptFriendRequest(envelope),
                            _ => throw new NotSupportedException($"Unknown notification type '{envelope.Type}'.")
                        };

                        if (notification is not null)
                        {
                            await unitOfWork.NotificationsRepository.AddAsync(notification, ct);

                            if (await unitOfWork.CompleteAsync(ct) <= 0)
                                throw new InvalidOperationException("Notification was not saved.");
                        }

                        await _receiver.CompleteMessageAsync(message, ct);

                        var rowsAltered = await unitOfWork.CompleteAsync(ct);
                        if(rowsAltered > 0)
                            await _receiver.CompleteMessageAsync(message, ct);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed processing message {MessageId}", message.MessageId);
                        // Abandoning immediately makes it available for retry instead of waiting for lock expiration
                        await _receiver.AbandonMessageAsync(message, cancellationToken: ct);
                    }
                }
            }

        }

        private static Notification BuildAcceptFriendRequest(NotificationEnvelope<JsonElement> envelope)
        {
            var payload = envelope.Payload.Deserialize<AcceptFriendRequestPayload>(JsonOptions)
                          ?? throw new JsonException("Missing AcceptFriendRequest payload.");

            return new Notification
            {
                RecipientUserId = payload.RecipientUserId,
                ActorUserId = payload.UserId,
                NotificationType = envelope.Type,
                CreatedAtUtc = envelope.CreatedAtUtc.UtcDateTime,
                Data = envelope.Payload.GetRawText()
            };
        }

        private async Task<Notification?> BuildPostCommentedAsync(
            NotificationEnvelope<JsonElement> envelope, CancellationToken ct)
        {
            var payload = envelope.Payload.Deserialize<PostCommentedPayload>(JsonOptions)
                          ?? throw new JsonException("Missing PostCommented payload.");

            if (string.IsNullOrWhiteSpace(payload.UserId) || payload.PostId is null || payload.ParentPostId <= 0)
                throw new JsonException("Invalid PostCommented payload.");

            var parent = await unitOfWork.PostRepository.GetByIdAsync(payload.ParentPostId, ct);
            if (parent?.UserId is null || parent.UserId == payload.UserId)
                return null;

            return new Notification
            {
                RecipientUserId = parent.UserId,
                ActorUserId = payload.UserId,
                NotificationType = envelope.Type,
                CreatedAtUtc = envelope.CreatedAtUtc.UtcDateTime,
                Data = envelope.Payload.GetRawText()
            };
        }

        private static Notification? BuildPostTagged(NotificationEnvelope<JsonElement> envelope)
        {
            var payload = envelope.Payload.Deserialize<PostTaggedPayload>(JsonOptions)
                          ?? throw new JsonException("Missing PostTagged payload.");

            if (string.IsNullOrWhiteSpace(payload.UserId) || payload.PostId is null or <= 0
                || string.IsNullOrWhiteSpace(payload.RecipientUserId))
                throw new JsonException("Invalid PostTagged payload.");

            if (payload.UserId == payload.RecipientUserId)
                return null;

            return new Notification
            {
                RecipientUserId = payload.RecipientUserId,
                ActorUserId = payload.UserId,
                NotificationType = envelope.Type,
                CreatedAtUtc = envelope.CreatedAtUtc.UtcDateTime,
                Data = envelope.Payload.GetRawText()
            };
        }

        private sealed record PostLikedPayload(string UserId, int PostId);

        private async Task<Notification?> BuildPostLikedAsync(
            NotificationEnvelope<JsonElement> envelope, CancellationToken ct)
        {
            var payload = envelope.Payload.Deserialize<PostLikedPayload>(JsonOptions)
                          ?? throw new JsonException("Missing PostLiked payload.");

            var post = await unitOfWork.PostRepository.GetByIdAsync(payload.PostId, ct);

            // No one to notify: post is gone, has no owner, or the owner liked it
            if (post?.UserId is null || post.UserId == payload.UserId)
                return null;

            return new Notification
            {
                RecipientUserId = post.UserId,
                ActorUserId = payload.UserId,
                NotificationType = envelope.Type,
                CreatedAtUtc = envelope.CreatedAtUtc.UtcDateTime,
                Data = envelope.Payload.GetRawText()
            };
        }
    }
}
