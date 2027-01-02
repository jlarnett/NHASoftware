using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Controllers.WebAPIs;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.FriendSystem;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests;

[TestClass]
public class NotificationPostTests
{
    [TestMethod]
    [DataRow("PostLiked", false)]
    [DataRow("PostCommented", true)]
    [DataRow("PostTagged", true)]
    public async Task Post_ReturnsPostAndCommentsForOwnedNotification(string type, bool targetIsComment)
    {
        var (controller, unitOfWork, builder) = CreateController();
        unitOfWork.NotificationsRepository.GetByIdAsync(1, Arg.Any<CancellationToken>())
            .Returns(new Notification { RecipientUserId = "me", NotificationType = type, Data = "{\"postId\":20}" });
        var actor = new ApplicationUser { Id = "author", DisplayName = "Author" };
        var parent = new Post { Id = 10, User = actor, UserId = "author", Summary = "Parent" };
        var target = targetIsComment ? new Post { Id = 20, ParentPostId = 10, User = actor } : new Post { Id = 20, User = actor, UserId = "author", Summary = "Parent" };
        unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(20, Arg.Any<CancellationToken>()).Returns(target);
        unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(10, Arg.Any<CancellationToken>()).Returns(parent);
        var comments = new List<PostDTO> { new() { Id = 21, User = actor } };
        builder.FindPostChildren(targetIsComment ? 10 : 20, Arg.Any<CancellationToken>()).Returns(comments);
        unitOfWork.PostImageRepository.GetPostIdsWithImagesAsync(Arg.Any<IEnumerable<int>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<int> { 21 });

        var result = await controller.Post(1, CancellationToken.None);

        var partial = result as PartialViewResult;
        Assert.IsNotNull(partial);
        var model = ((PostDTO Post, List<PostDTO> Comments, int? TargetId))partial.Model!;
        Assert.AreEqual(targetIsComment ? 10 : 20, model.Post.Id);
        Assert.AreEqual(20, model.TargetId);
        Assert.IsTrue(model.Comments[0].HasMediaAttached);
        Assert.IsFalse(model.Post.HasMediaAttached);
    }

    [TestMethod]
    [DataRow("other", "PostLiked", "{\"postId\":20}")]
    [DataRow("me", "AcceptFriendRequest", "{\"postId\":20}")]
    [DataRow("me", "PostTagged", "{bad json")]
    [DataRow("me", "PostTagged", "{\"postId\":\"20\"}")]
    [DataRow("me", "PostTagged", "{\"postId\":0}")]
    public async Task Post_RejectsOtherUsersAndInvalidPayloads(string recipient, string type, string data)
    {
        var (controller, unitOfWork, _) = CreateController();
        unitOfWork.NotificationsRepository.GetByIdAsync(1, Arg.Any<CancellationToken>())
            .Returns(new Notification { RecipientUserId = recipient, NotificationType = type, Data = data });

        var result = await controller.Post(1, CancellationToken.None);

        Assert.IsInstanceOfType<NotFoundResult>(result);
        await unitOfWork.PostRepository.DidNotReceiveWithAnyArgs().GetPostByIDWithIncludesAsync(default);
    }

    [TestMethod]
    public async Task Post_RejectsDeletedPost()
    {
        var (controller, unitOfWork, _) = CreateController();
        unitOfWork.NotificationsRepository.GetByIdAsync(1, Arg.Any<CancellationToken>())
            .Returns(new Notification { RecipientUserId = "me", NotificationType = "PostLiked", Data = "{\"postId\":20}" });
        unitOfWork.PostRepository.GetPostByIDWithIncludesAsync(20, Arg.Any<CancellationToken>())
            .Returns(new Post { Id = 20, IsDeletedFlag = true });

        Assert.IsInstanceOfType<NotFoundResult>(await controller.Post(1, CancellationToken.None));
    }

    private static (NotificationModalController Controller, IUnitOfWork UnitOfWork, IPostBuilder Builder) CreateController()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var builder = Substitute.For<IPostBuilder>();
        var controller = new NotificationModalController(Substitute.For<IFriendSystem>(), unitOfWork, builder, NullLogger<NotificationModalController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "me")], "test"))
                }
            }
        };
        return (controller, unitOfWork, builder);
    }
}
