$(document).ready(function () {
    var pendingMutations = new Set();
    var refreshController;
    var refreshSequence = 0;

    function trackMutation(request) {
        pendingMutations.add(request);
        Promise.resolve(request).then(function () {
            pendingMutations.delete(request);
        }, function () {
            pendingMutations.delete(request);
        });
        return request;
    }

    function initializeNotificationMenus() {
        $('#friendRequestModal .notification-menu-toggle').each(function () {
            bootstrap.Dropdown.getOrCreateInstance(this, { popperConfig: { strategy: 'fixed' } });
        });
    }

    initializeNotificationMenus();

    async function refreshNotifications() {
        var sequence = ++refreshSequence;
        if (refreshController) {
            refreshController.abort();
        }
        refreshController = new AbortController();
        var controller = refreshController;
        var body = $('#friendRequestModal').find('.modal-body');
        var status = $('#notificationRefreshStatus');
        var content = $('#notificationModalContent');
        content.prop('inert', true);
        body.attr('aria-busy', 'true');
        status.removeClass('text-danger').text('Refreshing notifications...');

        try {
            await Promise.allSettled(Array.from(pendingMutations));
            if (sequence !== refreshSequence) return;

            var response = await fetch(body.attr('data-refresh-url'), {
                cache: 'no-store',
                signal: controller.signal
            });
            if (!response.ok || response.redirected) {
                throw new Error('Notification refresh failed: ' + response.status);
            }
            var html = await response.text();
            if (sequence !== refreshSequence) return;
            var refreshedContent = new DOMParser().parseFromString(html, 'text/html').getElementById('notificationModalContent');
            if (!refreshedContent || !/^\d+$/.test(refreshedContent.dataset.badgeCount || '')) {
                throw new Error('Notification refresh returned an invalid response.');
            }

            content.find('.notification-menu-toggle').each(function () {
                var dropdown = bootstrap.Dropdown.getInstance(this);
                if (dropdown) dropdown.dispose();
            });
            content.replaceWith(refreshedContent);
            $('#FriendRequestCounter').text(refreshedContent.dataset.badgeCount);
            initializeNotificationMenus();
            status.text('');
        } catch (error) {
            if (sequence === refreshSequence && error.name !== 'AbortError') {
                console.error(error);
                status.addClass('text-danger').text('Could not refresh notifications. Use the refresh button to try again.');
            }
        } finally {
            if (sequence === refreshSequence) {
                $('#notificationModalContent').prop('inert', false);
                body.removeAttr('aria-busy');
            }
        }
    }

    var postRequest;
    var postTrigger;
    function returnToNotifications() {
        if (postRequest) postRequest.abort();
        postRequest = null;
        $('#notificationPostView').prop('hidden', true);
        $('#notificationPostContent').empty();
        $('#notificationModalContent, #refreshNotificationsButton').prop('hidden', false);
        $('#friendModalLabel').text('Notifications');
    }

    async function openNotificationPost(url) {
        if (postRequest) postRequest.abort();
        var controller = new AbortController();
        postRequest = controller;
        $('#notificationModalContent, #refreshNotificationsButton').prop('hidden', true);
        $('#notificationPostView').prop('hidden', false);
        $('#friendModalLabel').text('Post and comments');
        var content = document.getElementById('notificationPostContent');
        content.textContent = 'Loading post...';
        document.getElementById('notificationPostBack').focus();
        try {
            var response = await fetch(url, { cache: 'no-store', signal: controller.signal });
            if (response.status === 404) {
                content.textContent = 'This post or comment is no longer available.';
                return;
            }
            if (!response.ok || response.redirected) throw new Error('Post request failed: ' + response.status);
            var html = await response.text();
            if (controller.signal.aborted) return;
            var parsed = new DOMParser().parseFromString(html, 'text/html');
            var thread = parsed.querySelector('.notification-post-thread');
            if (!thread) throw new Error('Post request returned an invalid response.');
            content.replaceChildren(thread);
            content.querySelectorAll('.notification-post-media').forEach(function (container) {
                loadNotificationMedia(container, controller.signal);
            });
        } catch (error) {
            if (error.name !== 'AbortError') {
                console.error(error);
                content.textContent = 'Could not load the post. Please go back and try again.';
            }
        }
    }

    async function loadNotificationMedia(container, signal) {
        try {
            var mediaUrl = document.getElementById('notificationPostView').dataset.mediaUrl;
            var response = await fetch(mediaUrl + encodeURIComponent(container.dataset.postId), { signal: signal });
            if (!response.ok || response.redirected) throw new Error('Attachment request failed: ' + response.status);
            var items = await response.json();
            if (signal.aborted) return;
            container.replaceChildren();
            items.forEach(function (item) {
                var media = document.createElement(item.isVideo ? 'video' : 'img');
                media.className = 'img-fluid rounded';
                media.style.maxHeight = '15rem';
                if (item.isVideo) {
                    media.controls = true;
                    media.preload = 'metadata';
                    media.src = item.mediaUrl;
                } else {
                    media.alt = 'Post attachment';
                    media.src = item.dataSource;
                }
                container.append(media);
            });
        } catch (error) {
            if (error.name !== 'AbortError') {
                console.error(error);
                container.textContent = 'Could not load attachments.';
            }
        }
    }

    $('#friendRequestModal').on('show.bs.modal', function () {
        returnToNotifications();
        refreshNotifications();
    });
    $('#friendRequestModal').on('hidden.bs.modal', returnToNotifications);
    $('#notificationPostBack').on('click', function () {
        returnToNotifications();
        if (postTrigger && postTrigger.isConnected) postTrigger.focus();
    });
    $('#refreshNotificationsButton').on('click', refreshNotifications);

    //Called whenever user clicks the friend requests actionbar icon. Displays the friend request popup modal.
    $('.friend-request-popup-btn').on('click', function() {
        var popup = document.getElementById("friend-request-popup-modal");
        popup.classList.toggle("show");
        console.log("Tried to show friend request modal.");
    });

    //Called whenever user clicks accept friend request btn.
    $('#friendRequestModal').on('click', '.accept-friend-request-btn', function (e) {
        var SendButton = $(e.target);
        var requestId = SendButton.attr("request-id");

        trackMutation($.get("/api/friend/acceptfriendrequest/" + requestId, function (data) {
            if (data.success) {
                console.log("Friend Request Accepted successfully");
                RemoveFriendRequestFromModal(requestId);
                DecrementFriendRequestCounter();
            }
            else {
                console.log("Friend Request Failed WAS NOT ACCEPTED !!!");
            }
        }));
    });

    //Called whenever user clicks decline friend request btn.
    $('#friendRequestModal').on('click', '.decline-friend-request-btn', function (e) {
        var SendButton = $(e.target);
        var requestId = SendButton.attr("request-id");

        trackMutation($.get("/api/friend/declinefriendrequest/" + requestId, function (data) {
            if (data.success) {
                console.log("Friend Request Declined successfully");
                RemoveFriendRequestFromModal(requestId);
                DecrementFriendRequestCounter();
            }
            else {
                console.log("Friend Request Decline Failed !!!");
            }
        }));
    });

    function markNotificationRead(notificationRow) {
        if (notificationRow.attr('data-unread') !== 'true') {
            return Promise.resolve();
        }

        var pendingRequest = notificationRow.data('readRequest');
        if (pendingRequest) {
            return pendingRequest;
        }

        var request = fetch('/api/notifications/' + notificationRow.attr('data-notification-id') + '/read', {
            method: 'POST',
            headers: { 'RequestVerificationToken': $('#friendRequestModal input[name="__RequestVerificationToken"]').val() },
            keepalive: true
        }).then(function (response) {
            if (!response.ok) {
                throw new Error('Failed to mark notification as read: ' + response.status);
            }
            if (notificationRow.attr('data-unread') === 'true') {
                notificationRow.attr('data-unread', 'false');
                notificationRow.find('.mark-notification-read-btn').closest('li').remove();
                DecrementFriendRequestCounter();
            }
        }).finally(function () {
            notificationRow.removeData('readRequest');
        });
        notificationRow.data('readRequest', request);
        return trackMutation(request);
    }

    function reportReadFailure(error) {
        console.error(error);
        alert('Could not mark the notification as read. Please try again.');
    }

    $('#friendRequestModal').on('click', '.mark-notification-read-btn', function () {
        markNotificationRead($(this).closest('.notification-row')).catch(reportReadFailure);
    });

    $('#friendRequestModal').on('click auxclick', '.notification-action', function (event) {
        var isLink = this.tagName === 'A';
        if (event.type === 'auxclick' && (!isLink || event.button !== 1)) {
            return;
        }

        var notificationRow = $(this).closest('.notification-row');
        if (this.classList.contains('notification-post-action') && event.type === 'click') {
            postTrigger = this;
            openNotificationPost(this.dataset.postUrl);
        }
        if (notificationRow.attr('data-unread') !== 'true') {
            return;
        }

        var normalLinkClick = isLink && event.type === 'click' && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey;
        if (normalLinkClick) {
            event.preventDefault();
        }

        var destination = this.href;
        markNotificationRead(notificationRow).then(function () {
            if (normalLinkClick) {
                window.location.assign(destination);
            }
        }).catch(reportReadFailure);
    });

    $('#friendRequestModal').on('click', '.delete-notification-btn', function () {
        var deleteButton = $(this);
        var notificationRow = deleteButton.closest('.notification-row');

        trackMutation($.ajax({
            url: "/api/notifications/" + deleteButton.attr("notification-id"),
            type: "DELETE",
            headers: { "RequestVerificationToken": $('#friendRequestModal input[name="__RequestVerificationToken"]').val() }
        }).done(function () {
            if (notificationRow.attr('data-unread') === 'true') {
                notificationRow.attr('data-unread', 'false');
                DecrementFriendRequestCounter();
            }
            notificationRow.remove();

            if ($('#friendRequestModal .notification-row').length === 0) {
                $('#noNotificationsMessage').removeClass('d-none');
            }
        }).fail(function () {
            console.log("Failed to delete notification");
        }));
    });

    $(".Top-Action-Bar").on('click', '.profile-link', function (e) {
        var SendButton = $(e.target);
        var userId = SendButton.attr("userId");
        var profileUrl = "Users/GetProfiles?userId=" + userId;
        UserNavigatedToLink(profileUrl);
    });
});

function RemoveFriendRequestFromModal(requestId) {

    var friendRequestDivSection = $("div[friend-request-id$=" + requestId + "]");
    friendRequestDivSection.remove();

    var friendRequestModalBody = $('#friendRequestList');
    console.log(friendRequestModalBody.children().length);

    if (friendRequestModalBody.children().length > 0) {

    }
    else {
        friendRequestModalBody.append('<div>No more friend requests! Go add more people! :)</div>');
    }

}


function DecrementFriendRequestCounter() {
    let requestCounter = $("#FriendRequestCounter");
    requestCounter.text(requestCounter.text() - 1);
}
