using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NHA.Website.Software.Entities.FriendSystem;
using NHA.Website.Software.Entities.Social_Entities;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Entities.ChatSystem;
using NHA.Website.Software.Entities.Forums;
using NHA.Website.Software.Entities.Game;
using NHA.Website.Software.Entities.Identity;
using NHA.Website.Software.Entities.Notifications;
using NHA.Website.Software.Entities.Session;
using NHA.Website.Software.Entities.Sponsors;

namespace NHA.Website.Software.DBContext;
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Post>().HasMany(p => p.Comments).WithOne(p => p.ParentPost).HasForeignKey(p => p.ParentPostId);
        builder.Entity<Post>().HasMany(p => p.PostImages).WithOne(p => p.Post).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<PostImage>().Property(p => p.MediaPath).HasMaxLength(260);
        builder.Entity<MyAnimeList>().HasIndex(item => new { item.OwnerId, item.AnimeId }).IsUnique();
        builder.Entity<MyGameList>().HasIndex(item => new { item.OwnerId, item.GameId }).IsUnique();
        builder.Entity<AnimePage>().HasIndex(item => item.MalId).IsUnique();
    }

    public DbSet<ForumSection>? ForumSections { get; set; }
    public DbSet<ForumTopic>? ForumTopics { get; set; }
    public DbSet<ForumPost>? ForumPosts { get; set; }
    public DbSet<ForumComment>? ForumComments { get; set; }
    public DbSet<AnimePage>? AnimePages { get; set; }
    public DbSet<AnimeEpisode>? AnimeEpisodes { get; set; }
    public DbSet<Post>? Posts { get; set; }
    public DbSet<UserLikes>? UserLikes { get; set; }
    public DbSet<FriendRequest>? FriendRequests { get; set; }
    public DbSet<Friends>? Friends { get; set; }
    public DbSet<PostImage>? PostImages { get; set; }
    public DbSet<SessionHistoryEvent> SessionHistory { get; set; } = default!;
    public DbSet<ChatMessage>? ChatMessages { get; set; }
    public DbSet<RemovedProfilePicturePath>? RemovedProfilePicturePaths { get; set; }
    public DbSet<SponsorAd>? Ads { get; set; }
    public DbSet<GamePage>? GamePages { get; set; }
    public DbSet <HiddenPost> HiddenPosts { get; set; }
    public DbSet<ReportedPost> ReportedPosts { get; set; }
    public DbSet<MyAnimeList> MyAnimeLists { get; set; }
    public DbSet<MyGameList> MyGameLists { get; set; }
    public DbSet<Notification> Notifications { get; set; }
}
