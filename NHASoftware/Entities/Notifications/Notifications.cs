using NHA.Website.Software.Entities.Identity;

namespace NHA.Website.Software.Entities.Notifications
{
    public class Notification
    {
        public int Id { get; set; }
        public string? RecipientUserId { get; set; }
        public ApplicationUser? RecipientUser { get; set; }
        public string? ActorUserId { get; set; }
        public ApplicationUser? ActorUser { get; set; }
        public string NotificationType { get; set; } = string.Empty;
        public string? Message { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime ReadAtUtc { get; set; }
        public string? Data { get; set; }
    }
}
