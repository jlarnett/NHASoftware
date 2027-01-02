namespace NHA.Website.Software.Services.Notifications
{
    public sealed record PostTaggedPayload(string? UserId, int? PostId, string RecipientUserId);
}
