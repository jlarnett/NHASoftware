$(window).on("load", function () {
    //triggered when modal is about to be shown
    $('#reportPostModal').on('show.bs.modal', function(e) {

        //get data-id attribute of the clicked element
        var postId = $(e.relatedTarget).data('postid');

        //populate the textbox
        $(e.currentTarget).find('input[name="PostId"]').val(postId);
    });

    $('#ContentFeed').on('click', '.delete-post-link' ,function (e) {

        var EventBtn = $(e.currentTarget);
        var postId = EventBtn.attr("post-id");
        var isComment = EventBtn.attr("is-comment");
        let uuid = EventBtn.attr("uuid");

        ContentFeedAjaxCalls.DeletePost(postId).then(function (response) {
            if (response.success === true) {
                if (isComment === "True") {
                    ContentFeedUtility.RemoveCommentFromContentFeedUI(postId);
                    ContentFeedUtility.DecrementPostCommentCounter(uuid);
                    SystemNotification.createNotification("Comment successfully removed");
                }
                else {
                    ContentFeedUtility.RemovePostFromContentFeedUI(postId);
                    SystemNotification.createNotification("Post successfully removed");
                }                    
            }
        }).catch(function (response) {
            console.warn("Failed to delete post from Server.");
            SystemNotification.createNotification("Failed to remove post");
        });
    });

    $('#ContentFeed').on('click', '.hide-post-link' ,function (e) {

        var EventBtn = $(e.target);
        var postId = EventBtn.attr("post-id");
        var isComment = EventBtn.attr("is-comment");
        let uuid = EventBtn.attr("uuid");

        ContentFeedAjaxCalls.HidePostFromProfile(postId).then(function (data) {
            if (data.success === true) {

                if (isComment === "True") {
                    ContentFeedUtility.RemoveCommentFromContentFeedUI(postId);
                    ContentFeedUtility.DecrementPostCommentCounter(uuid);
                }
                else {
                    ContentFeedUtility.RemovePostFromContentFeedUI(postId, true);
                }  

                SystemNotification.createNotification("You won’t see this post anymore");
            }
        }).catch(function (response) {
            console.log("Failed to send hide post request to Server.");
        });
    });

    $('#ContentFeed').on('click', '.unhide-post-link', function (e) {

        var EventBtn = $(e.target);
        var postId = EventBtn.attr("post-id");
        var isComment = EventBtn.attr("is-comment");

        ContentFeedAjaxCalls.UnhidePostFromProfile(postId).then(function (data) {
            if (data.success === true) {
                ContentFeedUtility.UnhidePostFromContentFeedUI(postId);
                SystemNotification.createNotification("You’ve restored this post");
            }
        }).catch(function (response) {
            console.log("Failed to send unhide post request to Server.");
        });
    });

    $('#ContentFeed').on('click', '.copy-share-link', async function (e) {
        e.preventDefault();

        var shareUrl = $(e.currentTarget).data('share-url');

        try {
            if (navigator.clipboard && window.isSecureContext) {
                await navigator.clipboard.writeText(shareUrl);
            }
            else {
                var temporaryInput = $('<input>');
                $('body').append(temporaryInput);
                temporaryInput.val(shareUrl).trigger('select');
                document.execCommand('copy');
                temporaryInput.remove();
            }

            SystemNotification.createNotification("Share link copied");
        }
        catch (error) {
            console.warn("Failed to copy share link.", error);
            SystemNotification.createNotification("Unable to copy share link");
        }
    });

    $('#ContentFeed').on('click', '.native-share-link', async function (e) {
        e.preventDefault();

        var shareButton = $(e.currentTarget);
        var shareTitle = shareButton.data('share-title');
        var shareUrl = shareButton.data('share-url');

        if (!navigator.share) {
            SystemNotification.createNotification("Sharing is not supported on this device");
            return;
        }

        try {
            await navigator.share({
                title: shareTitle,
                text: shareTitle,
                url: shareUrl
            });
        }
        catch (error) {
            if (error && error.name !== 'AbortError') {
                console.warn("Native share failed.", error);
                SystemNotification.createNotification("Unable to open share options");
            }
        }
    });



    $('#ContentFeed').on('click', '.report-post-link' ,function (e) {

    });

    $("#ContentFeed").on('click', '.profile-link', function (e) {
        var SendButton = $(e.target);
        var userId = SendButton.attr("userId");
        var profileUrl = "/Users/GetProfiles?userId=" + userId;
        UserNavigatedToLink(profileUrl);
    });

    var loadedPostsComments = [];

    //Testing Profile Hide Comments
    $("#ContentFeed").on("click", ".hide-comments", function(e) {
        e.preventDefault();

        var EventBtn = $(e.currentTarget);
        var postId = EventBtn.attr("post-id");
        var uniquePostId = EventBtn.attr("unique-post-id");
        var commentCount = EventBtn.attr("comment-count");
        var animationDuration = 250;

        var commentSectionElement = $("div[unique-comment-section='" + uniquePostId + "']");

        if (commentSectionElement.is(":visible")) {
            commentSectionElement.stop(true, true).slideUp(animationDuration);
            EventBtn.text("Show Comments (" + commentCount + ")")
        }
        else {
            //Fired whenever user clicks on Show Comment link && comment section is not yet visible
            commentSectionElement.stop(true, true).hide().slideDown(animationDuration);
            EventBtn.text("Hide Comments (" + commentCount + ")")

            if (!Utils.containsObject(uniquePostId, loadedPostsComments)) {
                ContentFeedUtility.LoadCommentsRedesign(postId, uniquePostId);
                loadedPostsComments.push(uniquePostId);
            }
        }
    });

    $("#SubmitBtn").on("click", function(e) {
        e.preventDefault();
        ContentFeedUtility.AddSpinnerSubmitPostBtn();
        let formData = ContentFeedInput.GetInputForm();

        ContentFeedAjaxCalls.CreatePost('/api/Posts/BasicPost', formData).then(function (response) {
            if (response.success) {
                //Clear summernote textbox after successful submission.
                ContentFeedUtility.RemoveSpinnerSubmitPostBtn();
                ContentFeedInput.ClearBasicPostForm();
                ContentFeedUtility.AddPostToContentFeedUI(response.post);
            }
        }).catch(function (response) {
            ContentFeedUtility.RemoveSpinnerSubmitPostBtn();
            if (response.responseJSON.message !== undefined) {
                $("#MainPostTextboxValidationMessage").text(response.responseJSON.message);
            }
            else {
                $("#MainPostTextboxValidationMessage").text(response.responseJSON.errors.Summary);
            }

            $("#MainPostTextboxValidationMessage").prop("hidden", false).removeClass("d-none").show(100);
        });
    });

   $("#SubmitCustomPostBtn").on("click", function(e) {
        e.preventDefault();
        ContentFeedUtility.AddSpinnerSubmitCustomPostBtn();


        let formData = ContentFeedInput.GetInputForm("custom");

        ContentFeedAjaxCalls.CreatePost('/api/Posts/CustomizedPost', formData).then(function (response) {

            if (response.success) {
                ContentFeedUtility.RemoveSpinnerSubmitCustomPostBtn();
                ContentFeedInput.ClearCustomPostForm();
                ContentFeedUtility.AddPostToContentFeedUI(response.post);
                ContentFeedUtility.HideCustomPostModal();
            }
        }).catch(function (response) {
            ContentFeedUtility.RemoveSpinnerSubmitCustomPostBtn();
            if (response.responseJSON.message !== undefined) {
                $("#CustomPostValidationMessage").text(response.responseJSON.message);
            }
            else {
                $("#CustomPostValidationMessage").text(response.responseJSON.errors.Summary);
            }
            $("#CustomPostValidationMessage").prop("hidden", false).removeClass("d-none").show(100);
        });
    });

    $("#ReportPostButton").on("click", function(e) {
        e.preventDefault();
        ContentFeedUtility.AddSpinnerReportPostBtn();
        let formData = ContentFeedInput.GetInputForm("report");

        ContentFeedAjaxCalls.CreatePost('/api/Posts/Report', formData).then(function (response) {

            if (response.success) {
                ContentFeedUtility.RemoveSpinnerReportPostBtn();
                ContentFeedInput.ClearReportPostForm();
                ContentFeedUtility.HideReportPostModal();
                SystemNotification.createNotification("Post successfully reported");
            }
        }).catch(function (response) {
            ContentFeedUtility.RemoveSpinnerReportPostBtn();
            if (response.responseJSON.message !== undefined) {
                $("#ReportPostValidationMessage").text(response.responseJSON.message);
            }
            else {
                $("#ReportPostValidationMessage").text(response.responseJSON.errors.Summary);
            }
            $("#ReportPostValidationMessage").prop("hidden", false).removeClass("d-none").show(100);
            SystemNotification.createNotification("Failed to report post");
        });
    });

    $('#ContentFeed').on('mousedown', '.comment-emoji-toggle', function () {
        $(this).closest('form').find('.summernote-comments').summernote('saveRange');
    });

    $('#ContentFeed').on('click', '.comment-emoji', function () {
        const editor = $(this).closest('form').find('.summernote-comments');
        editor.summernote('restoreRange');
        editor.summernote('insertText', $(this).text());
        editor.summernote('focus');
    });

    $("#ContentFeed").on("click", ".comment-send-btn", function (e) { 
        e.preventDefault();

        let SendButton = $(this);
        let uuid = SendButton.attr("unique-identifier");
        let parentPostId = SendButton.attr("parent-post-id");

        let formData = ContentFeedInput.GetInputForm("comment", uuid, parentPostId);
        SendButton.prop('disabled', true);

        ContentFeedAjaxCalls.CreatePost('/api/Posts/BasicPost', formData).then(function (response) {

            if (response.success) {
                //Clear summernote textbox after successful submission.
                ContentFeedInput.ClearCommentForm(uuid);
                ContentFeedUtility.AddCommentToContentFeedUI(uuid, response.post);
            }
        }).catch(function (response) {
            let validationMessageElement = $("span[unique-error-identifier$='"+ uuid +"']");
            let message = response.responseJSON?.message || response.responseJSON?.errors?.Summary;
            if (!message) {
                message = response.status === 413
                    ? 'The selected images are too large to upload together.'
                    : 'Unable to submit your comment. Please try again.';
            }
            validationMessageElement.text(message).prop("hidden", false).removeClass("d-none").show(100);
        }).always(function () {
            SendButton.prop('disabled', false);
        });
    });

});
