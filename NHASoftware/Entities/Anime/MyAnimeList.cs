using NHA.Website.Software.Entities.Identity;

namespace NHA.Website.Software.Entities.Anime
{
    public class MyAnimeList
    {
        public int Id { get; set; }
        public string OwnerId { get; set; } = string.Empty;
        public ApplicationUser? Owner { get; set; }
        public int AnimeId { get; set; }
        public AnimePage? Anime { get; set; }
    }
}
