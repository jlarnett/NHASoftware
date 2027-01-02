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
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests;

[TestClass]
public class PostTaggedNotificationTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public async Task SavedPost_PublishesOncePerValidTaggedUser(bool customized, bool comment)
    {
        const string summary = "<p>A valid post <a href='/Users/GetProfiles?userId=alice'>Alice</a> "
            + "<a href='https://example.test/USERS/GETPROFILES?x=1&amp;UserId=bob%2Bid'>Bob</a> "
            + "<a href='/Users/GetProfiles?userId=alice'>Again</a> "
            + "<a href='/Users/GetProfiles?userId=author'>Self</a> "
            + "<a href='/Users/GetProfiles?userId=missing'>Missing</a> "
            + "<a href='https://evil.test/Users/GetProfiles?userId=mallory'>External</a> "
            + "<a href='/Users/GetProfilesExtra?userId=mallory'>Wrong path</a> "
            + "<a href='/Users/GetProfiles?userId=alice&amp;userId=mallory'>Ambiguous</a></p>";
        var (controller, publisher, _) = CreateController(summary, comment ? 10 : null, 1);

        var result = customized
            ? await controller.CreateCustomizedPost(new PostDTO { Summary = summary }, CancellationToken.None)
            : await controller.CreateBasicPost(new PostDTO { Summary = summary, ParentPostId = comment ? 10 : null }, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(CreatedResult));
        await publisher.Received(1).PublishAsync("PostTagged", new PostTaggedPayload("author", 20, "alice"), "trace", CancellationToken.None);
        await publisher.Received(1).PublishAsync("PostTagged", new PostTaggedPayload("author", 20, "bob+id"), "trace", CancellationToken.None);
        await publisher.Received(2).PublishAsync("PostTagged", Arg.Any<PostTaggedPayload>(), "trace", CancellationToken.None);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task UnsavedPost_DoesNotPublishTaggedNotification(bool customized)
    {
        const string summary = "<p>A valid post <a href='/Users/GetProfiles?userId=alice'>Alice</a></p>";
        var (controller, publisher, _) = CreateController(summary, null, 0);

        var result = customized
            ? await controller.CreateCustomizedPost(new PostDTO { Summary = summary }, CancellationToken.None)
            : await controller.CreateBasicPost(new PostDTO { Summary = summary }, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(BadRequestObjectResult));
        await publisher.DidNotReceiveWithAnyArgs().PublishAsync<PostTaggedPayload>(default!, default!);
    }

    [TestMethod]
    public async Task PlainTextProfileUrl_DoesNotPublishTaggedNotification()
    {
        const string summary = "<p>See /Users/GetProfiles?userId=alice</p>";
        var (controller, publisher, _) = CreateController(summary, null, 1);

        var result = await controller.CreateBasicPost(new PostDTO { Summary = summary }, CancellationToken.None);

        Assert.IsInstanceOfType(result, typeof(CreatedResult));
        await publisher.DidNotReceiveWithAnyArgs().PublishAsync<PostTaggedPayload>(default!, default!);
    }

    [TestMethod]
    public async Task ProfileLink_RespectsApplicationPathBase()
    {
        const string summary = "<p>A valid post <a href='/app/Users/GetProfiles?userId=alice'>Alice</a></p>";
        var (controller, publisher, _) = CreateController(summary, null, 1);
        controller.HttpContext.Request.PathBase = "/app";

        await controller.CreateBasicPost(new PostDTO { Summary = summary }, CancellationToken.None);

        await publisher.Received(1).PublishAsync("PostTagged", new PostTaggedPayload("author", 20, "alice"), "trace", CancellationToken.None);
    }

    [TestMethod]
    [DataRow("recipient", true)]
    [DataRow("author", false)]
    public async Task Subscriber_PersistsTaggedNotificationExceptForSelf(string recipientId, bool shouldNotify)
    {
        var receiver = Substitute.For<ServiceBusReceiver>();
        var factory = Substitute.For<IAzureClientFactory<ServiceBusReceiver>>();
        factory.CreateClient("notifications").Returns(receiver);
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.CompleteAsync(Arg.Any<CancellationToken>()).Returns(shouldNotify ? 1 : 0, 0);
        var createdAt = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var envelope = new NotificationEnvelope<PostTaggedPayload>("PostTagged", new("author", 20, recipientId), createdAt);
        var message = ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString(JsonSerializer.Serialize(envelope, new JsonSerializerOptions(JsonSerializerDefaults.Web))));
        receiver.ReceiveMessagesAsync(Arg.Any<int>(), Arg.Any<TimeSpan?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>([message]),
                Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>([]));
        var subscriber = new ServiceBusNotificationSubscriber(factory, NullLogger<ServiceBusNotificationSubscriber>.Instance, unitOfWork);

        await subscriber.ReadAsync();

        await unitOfWork.NotificationsRepository.Received(shouldNotify ? 1 : 0).AddAsync(
            Arg.Is<Notification>(n => n.RecipientUserId == recipientId && n.ActorUserId == "author"
                && n.NotificationType == "PostTagged" && n.CreatedAtUtc == createdAt.UtcDateTime
                && n.Data != null && n.Data.Contains("\"postId\":20")), Arg.Any<CancellationToken>());
        await receiver.Received(1).CompleteMessageAsync(message, Arg.Any<CancellationToken>());
    }

    private static (PostsController Controller, INotificationPublisher Publisher, IUnitOfWork UnitOfWork) CreateController(
        string summary, int? parentId, int savedRows)
    {
        var mapper = Substitute.For<IMapper>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        var builder = Substitute.For<IPostBuilder>();
        var publisher = Substitute.For<INotificationPublisher>();
        var post = new Post { Id = 20, ParentPostId = parentId };
        mapper.Map<PostDTO, Post>(Arg.Any<PostDTO>()).Returns(post);
        userManager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns("author");
        userManager.FindByIdAsync(Arg.Any<string>()).Returns(call =>
            Task.FromResult(call.Arg<string>() is "alice" or "bob+id" ? new ApplicationUser { Id = call.Arg<string>() } : null)!);
        unitOfWork.CompleteAsync(Arg.Any<CancellationToken>()).Returns(savedRows);
        builder.LocateNewlyCreatedPost(post, Arg.Any<CancellationToken>())
            .Returns(new PostDTO { Id = 20, ParentPostId = parentId, Summary = summary });
        var context = new DefaultHttpContext { TraceIdentifier = "trace" };
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("example.test");
        var controller = new PostsController(mapper, unitOfWork, userManager, NullLogger<PostDTO>.Instance,
            null!, null!, null!, Substitute.For<ICacheLoadingManager>(), builder, null!, null!, null!, publisher)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        return (controller, publisher, unitOfWork);
    }
}
