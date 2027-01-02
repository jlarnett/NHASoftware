using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using NHA.Website.Software.ConsumableEntities.DTOs;
using NHA.Website.Software.Controllers.WebAPIs.SocialAPI;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Services.CacheLoadingManager;
using NHA.Website.Software.Services.FileExtensionValidator;
using NHA.Website.Software.Services.Notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NHA.Website.Software.Services.Social.PostBuilderService;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests;

[TestClass]
public class CommentMediaTests
{
    private IUnitOfWork _unitOfWork = null!;
    private PostsController _controller = null!;
    private Post _post = null!;

    [TestInitialize]
    public void Setup()
    {
        _unitOfWork = Substitute.For<IUnitOfWork>();
        var mapper = Substitute.For<IMapper>();
        _post = new Post { Id = 20, ParentPostId = 10 };
        mapper.Map<PostDTO, Post>(Arg.Any<PostDTO>()).Returns(_post);
        var userManager = Substitute.For<UserManager<ApplicationUser>>(
            Substitute.For<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns("commenter");
        var builder = Substitute.For<IPostBuilder>();
        builder.LocateNewlyCreatedPost(_post, Arg.Any<CancellationToken>())
            .Returns(new PostDTO { Id = 20, ParentPostId = 10, HasMediaAttached = true });
        _unitOfWork.CompleteAsync(Arg.Any<CancellationToken>()).Returns(1);
        _controller = new PostsController(mapper, _unitOfWork, userManager, NullLogger<PostDTO>.Instance,
            new FileExtensionValidator(), null!, null!, Substitute.For<ICacheLoadingManager>(), builder,
            null!, null!, null!, Substitute.For<INotificationPublisher>())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    [TestMethod]
    public async Task ImageOnlyComment_SavesImageWithCommentInOneCommit()
    {
        byte[] imageBytes = [1, 2, 3];
        var image = new FormFile(new MemoryStream(imageBytes), 0, imageBytes.Length, "MediaFiles", "image.png");
        var result = await _controller.CreateBasicPost(new PostDTO
        {
            ParentPostId = 10, Summary = "<p><br></p>", MediaFiles = [image]
        }, CancellationToken.None);

        Assert.IsInstanceOfType<CreatedResult>(result);
        Assert.AreEqual(1, _post.PostImages.Count);
        var savedImage = _post.PostImages.Single();
        CollectionAssert.AreEqual(imageBytes, savedImage.ImageBytes);
        Assert.AreEqual(".png", savedImage.FileExtensionType);
        await _unitOfWork.PostRepository.Received(1).AddAsync(_post, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task EmojiOnlyComment_IsAccepted()
    {
        var result = await _controller.CreateBasicPost(new PostDTO { ParentPostId = 10, Summary = "<p>👍</p>" }, CancellationToken.None);
        Assert.IsInstanceOfType<CreatedResult>(result);
    }

    [TestMethod]
    [DataRow("<p>&nbsp;</p>", true)]
    [DataRow("short", false)]
    public async Task EmptyCommentAndShortPost_AreRejected(string summary, bool comment)
    {
        var result = await _controller.CreateBasicPost(new PostDTO { ParentPostId = comment ? 10 : null, Summary = summary }, CancellationToken.None);
        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [DataRow("image.svg", 3L)]
    [DataRow("image.png", 0L)]
    [DataRow("image.png", 5242881L)]
    public async Task InvalidCommentImages_AreRejectedBeforeSaving(string name, long length)
    {
        var file = Substitute.For<IFormFile>();
        file.FileName.Returns(name);
        file.Length.Returns(length);
        var result = await _controller.CreateBasicPost(new PostDTO { ParentPostId = 10, Summary = "hello", MediaFiles = [file] }, CancellationToken.None);
        Assert.IsInstanceOfType<BadRequestObjectResult>(result);
        await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
    }
}
