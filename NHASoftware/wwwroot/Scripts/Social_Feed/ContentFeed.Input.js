class ContentFeedInput {

    static GetInputForm(inputType = "basic", uuid = undefined, parentPostId = undefined) {

        if (inputType === "basic") {
            let form = document.getElementById("BasicPostForm");
            let formData = new FormData(form);
            formData.set("Summary", $("#MainPostTextbox").summernote("code"))
            return formData;
        }

        if (inputType === "custom") {
            let form = document.getElementById("CustomPostForm");
            let formData = new FormData(form);
            formData.set("Summary", $("#CustomPostTextbox").summernote("code"))
            return formData;
        }

        if (inputType === "comment" && uuid !== undefined && parentPostId !== undefined) {
            let form = document.querySelector('[comment-form-uuid="' + uuid + '"]');
            let formData = new FormData(form);

            let commentTextboxJqueryLocator = '[comment-textbox-uuid="' + uuid + '"]';
            let commentText = $(commentTextboxJqueryLocator).summernote('code');
            formData.set("ParentPostId", parentPostId);
            formData.set("Summary", commentText);
            for (const file of form.querySelector('.comment-image-input').files) {
                formData.append('MediaFiles', file);
            }
            return formData;
        }

        if(inputType === "report") {
            let form = document.getElementById("ReportPostForm");
            let formData = new FormData(form);
            formData.set("ExtraInformation", $($("#ReportPostTextbox").summernote("code")).text())
            return formData;
        }
    }

    static ClearCustomPostForm() {
        $("#CustomPostTextbox").summernote('reset');
        $("#CustomPostMediaFileInput").val(null);
        $("#CustomPostValidationMessage").hide("slow", function () { $(this).prop("hidden", true); });
    }

    static ClearReportPostForm() {
        $("#ReportPostTextbox").summernote('reset');
        $("#ReportPostValidationMessage").hide("slow", function () { $(this).prop("hidden", true); });
    }

    static ClearBasicPostForm() {
        $("#MainPostTextbox").summernote('reset');
        $("#MainPostTextboxValidationMessage").hide("slow", function () { $(this).prop("hidden", true); });
    }

    static ClearCommentForm(uuid) {
        var commentTextboxJqueryLocator = '[comment-textbox-uuid="' + uuid + '"]';
        $(commentTextboxJqueryLocator).summernote("reset");
        const form = document.querySelector('[comment-form-uuid="' + uuid + '"]');
        form.querySelector('.comment-image-input').value = '';
        $("span[unique-error-identifier$='"+ uuid +"']").hide("slow", function () { $(this).prop("hidden", true); });
    }
}