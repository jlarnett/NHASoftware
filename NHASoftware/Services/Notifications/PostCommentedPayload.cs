namespace NHA.Website.Software.Services.Notifications
{
    public sealed record PostCommentedPayload(string? UserId, int? PostId, int ParentPostId);
}
