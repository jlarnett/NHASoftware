using System.Security.Claims;
using System.Text.Json;
using AutoMapper;
using Azure.Messaging.ServiceBus;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Controllers.WebAPIs.SocialAPI;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests;

[TestClass]
public class PostCommentNotificationTests
{
    [TestMethod]
    [DataRow(10, 1, true)]
    [DataRow(null, 1, false)]
    [DataRow(10, 0, false)]
    public async Task CreateBasicPost_PublishesOnlyForSavedComments(int? parentId, int savedRows, bool shouldPublish)
    {
        var mapper = Substitute.For<IMapper>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        var builder = Substitute.For<IPostBuilder>();
        var publisher = Substitute.For<INotificationPublisher>();
        var post = new Post { Id = 20, ParentPostId = parentId };
        mapper.Map<PostDTO, Post>(Arg.Any<PostDTO>()).Returns(post);
        userManager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns("commenter");
        unitOfWork.CompleteAsync(Arg.Any<CancellationToken>()).Returns(savedRows);
        builder.LocateNewlyCreatedPost(post, Arg.Any<CancellationToken>())
            .Returns(new PostDTO { Id = 20, ParentPostId = parentId });
        var context = new DefaultHttpContext { TraceIdentifier = "trace" };
        var controller = new PostsController(mapper, unitOfWork, userManager, NullLogger<PostDTO>.Instance,
            null!, null!, null!, Substitute.For<NHA.Website.Software.Services.CacheLoadingManager.ICacheLoadingManager>(),
            builder, null!, null!, null!, publisher)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };

        var result = await controller.CreateBasicPost(new PostDTO { Summary = "A valid comment" }, CancellationToken.None);

        Assert.IsInstanceOfType(result, savedRows > 0 ? typeof(CreatedResult) : typeof(BadRequestObjectResult));
        if (shouldPublish)
        {
            await publisher.Received(1).PublishAsync(
                "PostCommented", new PostCommentedPayload("commenter", 20, parentId!.Value), "trace", CancellationToken.None);
        }
        else
        {
            await publisher.DidNotReceiveWithAnyArgs().PublishAsync<PostCommentedPayload>(default!, default!);
        }
    }

    [TestMethod]
    [DataRow("author", true)]
    [DataRow("commenter", false)]
    [DataRow(null, false)]
    public async Task Subscriber_NotifiesParentAuthorExceptForSelfOrMissingParent(string? parentAuthor, bool shouldNotify)
    {
        var receiver = Substitute.For<ServiceBusReceiver>();
        var factory = Substitute.For<IAzureClientFactory<ServiceBusReceiver>>();
        factory.CreateClient("notifications").Returns(receiver);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.PostRepository.GetByIdAsync(10, Arg.Any<CancellationToken>())
            .Returns(parentAuthor == null ? null : new Post { Id = 10, UserId = parentAuthor });
        unitOfWork.CompleteAsync(Arg.Any<CancellationToken>()).Returns(shouldNotify ? 1 : 0, 0);
        var createdAt = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var envelope = new NotificationEnvelope<PostCommentedPayload>("PostCommented", new("commenter", 20, 10), createdAt);
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString(JsonSerializer.Serialize(envelope, new JsonSerializerOptions(JsonSerializerDefaults.Web))));
        receiver.ReceiveMessagesAsync(Arg.Any<int>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>([message]),
                Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>([]));
        var subscriber = new ServiceBusNotificationSubscriber(factory, NullLogger<ServiceBusNotificationSubscriber>.Instance, unitOfWork);

        await subscriber.ReadAsync();

        await unitOfWork.NotificationsRepository.Received(shouldNotify ? 1 : 0).AddAsync(
            Arg.Is<Notification>(n => n.RecipientUserId == parentAuthor && n.ActorUserId == "commenter"
                && n.NotificationType == "PostCommented" && n.CreatedAtUtc == createdAt.UtcDateTime
                && n.Data != null && n.Data.Contains("\"postId\":20")), Arg.Any<CancellationToken>());
        await receiver.Received(1).CompleteMessageAsync(message, Arg.Any<CancellationToken>());
    }
}
