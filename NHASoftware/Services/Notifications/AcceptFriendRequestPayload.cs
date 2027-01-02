namespace NHA.Website.Software.Services.Notifications
{
    /// <param name="UserId">The user who accepted the request</param>
    /// <param name="RecipientUserId">The user who sent the request and gets notified</param>
    public sealed record AcceptFriendRequestPayload(string UserId, string RecipientUserId);
}
