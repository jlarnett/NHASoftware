using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace NHA.Website.Software.Entities.Anime;
public class AnimePage
{
    public int Id { get; set; }
    public int? MalId { get; set; }

    [DisplayName("Anime Name")]
    [MaxLength(2500)]
    public string AnimeName { get; set; } = string.Empty;

    [DisplayName("Anime English Name")]
    [MaxLength(2500)]
    public string? AnimeEnglishName { get; set; } = string.Empty;

    [DisplayName("Anime Japanese Name")]
    [MaxLength(2500)]
    public string? AnimeJapaneseName { get; set; } = string.Empty;
    
    [DisplayName("Anime Summary")]
    public string AnimeSummary { get; set; } = string.Empty;

    [DisplayName("Anime Background")]
    public string AnimeBackground { get; set; } = string.Empty;

    [DisplayName("Anime External Image Url")] 
    public string? AnimeImageUrl { get; set; } = string.Empty;
    
    [DisplayName("Anime Jikan Score")] 
    public double? AnimeJikanScore { get; set; } = 0;
    
    [DisplayName("Anime Airing Status")] 
    [MaxLength(200)]
    public string? AnimeStatus { get; set; } = string.Empty;
    
    [DisplayName("Anime Genres")] 
    [MaxLength(200)]
    public string? AnimeGenres { get; set; } = string.Empty;

    public int UpVotes { get; set; }
    public int DownVotes { get; set; }
    public bool Featured { get; set; } = false;


    [DisplayName("Anime Trailer Url")]
    [MaxLength(200)]
    public string? TrailerUrl { get; set; }

    [DisplayName("Episode Count")]
    public int EpisodeCount { get; set; } = 1;

    [DisplayName("Platforms")]
    [MaxLength(2000)]
    public string? Platforms { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Rating { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Type { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? EpisodeDuration { get; set; } = string.Empty;
}
