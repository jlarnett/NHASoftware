using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NHA.Website.Software.Controllers.WebAPIs;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Services.notifications;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;
using NSubstitute;

namespace NHA.Unit.Tests.NotificationTests
{
    [TestClass]
    public class NotificationsControllerTests
    {
        private IUnitOfWork _unitOfWork = null!;
        private INotificationRepository _repository = null!;
        private NotificationsController _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _unitOfWork = Substitute.For<IUnitOfWork>();
            _repository = Substitute.For<INotificationRepository>();
            _unitOfWork.NotificationsRepository.Returns(_repository);

            var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "me")], "test"));
            _sut = new NotificationsController(_unitOfWork)
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = user } }
            };
        }

        [TestMethod]
        public async Task MarkNotificationAsRead_SavesTheUsersOwnNotification()
        {
            var notification = new Notification { Id = 3, RecipientUserId = "me", ReadAtUtc = DateTime.MinValue };
            _repository.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(notification);

            var result = await _sut.MarkNotificationAsRead(3, CancellationToken.None);

            Assert.IsInstanceOfType<NoContentResult>(result);
            Assert.AreNotEqual(DateTime.MinValue, notification.ReadAtUtc);
            await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task MarkNotificationAsRead_ReturnsNotFound_ForAnotherUsersNotification()
        {
            _repository.GetByIdAsync(4, Arg.Any<CancellationToken>())
                .Returns(new Notification { Id = 4, RecipientUserId = "someone-else", ReadAtUtc = DateTime.MinValue });

            var result = await _sut.MarkNotificationAsRead(4, CancellationToken.None);

            Assert.IsInstanceOfType<NotFoundResult>(result);
            await _unitOfWork.DidNotReceive().CompleteAsync(Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task DeleteNotification_RemovesTheUsersOwnNotification()
        {
            var notification = new Notification { Id = 1, RecipientUserId = "me" };
            _repository.GetByIdAsync(1, Arg.Any<CancellationToken>()).Returns(notification);

            var result = await _sut.DeleteNotification(1, CancellationToken.None);

            Assert.IsInstanceOfType<NoContentResult>(result);
            _repository.Received(1).Remove(notification);
            await _unitOfWork.Received(1).CompleteAsync(Arg.Any<CancellationToken>());
        }

        [TestMethod]
        public async Task DeleteNotification_ReturnsNotFound_ForAnotherUsersNotification()
        {
            _repository.GetByIdAsync(2, Arg.Any<CancellationToken>())
                .Returns(new Notification { Id = 2, RecipientUserId = "someone-else" });

            var result = await _sut.DeleteNotification(2, CancellationToken.None);

            Assert.IsInstanceOfType<NotFoundResult>(result);
            _repository.DidNotReceive().Remove(Arg.Any<Notification>());
        }
    }
}
