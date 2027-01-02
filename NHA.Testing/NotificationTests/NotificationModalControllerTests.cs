using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Controllers.WebAPIs;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Services.FriendSystem;
using NHA.Website.Software.Services.notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests;

[TestClass]
public class NotificationModalControllerTests
{
    [TestMethod]
    public async Task Content_LoadsBothListsForAuthenticatedUser()
    {
        var friendSystem = Substitute.For<IFriendSystem>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var repository = Substitute.For<INotificationRepository>();
        unitOfWork.NotificationsRepository.Returns(repository);
        var requests = new List<FriendRequestDTO> { new() { Id = 1 } };
        var notifications = new List<Notification> { new() { Id = 2 } };
        friendSystem.GetPendingFriendRequestsAsync("me").Returns(requests);
        repository.GetForRecipientAsync("me", Arg.Any<CancellationToken>()).Returns(notifications);
        var controller = new NotificationModalController(friendSystem, unitOfWork, Substitute.For<IPostBuilder>(), NullLogger<NotificationModalController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "me")], "test"))
                }
            }
        };

        var result = await controller.Content(CancellationToken.None);

        Assert.IsInstanceOfType<PartialViewResult>(result);
        var partial = (PartialViewResult)result;
        Assert.AreEqual("~/Views/Shared/Navigation/_NotificationModalContent.cshtml", partial.ViewName);
        var model = ((List<FriendRequestDTO> Requests, List<Notification> Notifications))partial.Model!;
        Assert.AreSame(requests, model.Requests);
        Assert.AreSame(notifications, model.Notifications);
        await friendSystem.Received(1).GetPendingFriendRequestsAsync("me");
        await repository.Received(1).GetForRecipientAsync("me", CancellationToken.None);
    }

    [TestMethod]
    public async Task Content_RejectsUserWithoutIdentifier()
    {
        var friendSystem = Substitute.For<IFriendSystem>();
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var controller = new NotificationModalController(friendSystem, unitOfWork, Substitute.For<IPostBuilder>(), NullLogger<NotificationModalController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.Content(CancellationToken.None);

        Assert.IsInstanceOfType<UnauthorizedResult>(result);
        await friendSystem.DidNotReceive().GetPendingFriendRequestsAsync(Arg.Any<string>());
    }
}
