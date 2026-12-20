using NHA.Website.Software.Entities.Identity;

namespace NHA.Website.Software.Entities.Game
{
    public class MyGameList
    {
        public int Id { get; set; }
        public string OwnerId { get; set; } = string.Empty;
        public ApplicationUser? Owner { get; set; }
        public int GameId { get; set; }
        public GamePage? Game { get; set; }
    }
}
