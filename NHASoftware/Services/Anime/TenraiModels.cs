namespace NHA.Website.Software.Services.Anime;

public sealed class TenraiPage<T>
{
    public TenraiPagination? Pagination { get; set; }
    public List<T>? Data { get; set; }
}

public sealed class TenraiResponse<T>
{
    public T? Data { get; set; }
}

public sealed class TenraiPagination
{
    public int LastVisiblePage { get; set; }
    public bool? HasNextPage { get; set; }
    public int? CurrentPage { get; set; }
    public TenraiPageItems? Items { get; set; }
}

public sealed class TenraiPageItems
{
    public int Count { get; set; }
    public int Total { get; set; }
    public int PerPage { get; set; }
}

public sealed class TenraiAnime
{
    public int MalId { get; set; }
    public string? Url { get; set; }
    public TenraiImages? Images { get; set; }
    public TenraiTrailer? Trailer { get; set; }
    public bool Approved { get; set; }
    public List<TenraiTitle> Titles { get; set; } = [];
    public string? Title { get; set; }
    public string? TitleEnglish { get; set; }
    public string? TitleJapanese { get; set; }
    public List<string> TitleSynonyms { get; set; } = [];
    public string? Type { get; set; }
    public string? Source { get; set; }
    public int? Episodes { get; set; }
    public string? Status { get; set; }
    public bool Airing { get; set; }
    public TenraiDateRange? Aired { get; set; }
    public string? Duration { get; set; }
    public string? Rating { get; set; }
    public double? Score { get; set; }
    public int? ScoredBy { get; set; }
    public int? Rank { get; set; }
    public int? Popularity { get; set; }
    public int? Members { get; set; }
    public int? Favorites { get; set; }
    public string? Synopsis { get; set; }
    public string? Background { get; set; }
    public string? Season { get; set; }
    public int? Year { get; set; }
    public TenraiBroadcast? Broadcast { get; set; }
    public List<TenraiReference> Producers { get; set; } = [];
    public List<TenraiReference> Licensors { get; set; } = [];
    public List<TenraiReference> Studios { get; set; } = [];
    public List<TenraiReference> Genres { get; set; } = [];
    public List<TenraiReference> ExplicitGenres { get; set; } = [];
    public List<TenraiReference> Themes { get; set; } = [];
    public List<TenraiReference> Demographics { get; set; } = [];
}

public sealed class TenraiImages
{
    public TenraiImageUrls? Jpg { get; set; }
    public TenraiImageUrls? Webp { get; set; }
}

public sealed class TenraiImageUrls
{
    public string? ImageUrl { get; set; }
    public string? SmallImageUrl { get; set; }
    public string? LargeImageUrl { get; set; }
    public string? MediumImageUrl { get; set; }
    public string? MaximumImageUrl { get; set; }
}

public sealed class TenraiTrailer
{
    public string? YoutubeId { get; set; }
    public string? Url { get; set; }
    public string? EmbedUrl { get; set; }
    public TenraiImageUrls? Images { get; set; }
    public string? Title { get; set; }
    public long? Views { get; set; }
    public long? Likes { get; set; }
    public long? Dislikes { get; set; }
    public long? CommentCount { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public string? Duration { get; set; }
    public string? PrivacyStatus { get; set; }
    public TenraiRegionRestriction? RegionRestriction { get; set; }
    public bool? Embeddable { get; set; }
}

public sealed class TenraiRegionRestriction
{
    public List<string>? Allowed { get; set; }
    public List<string>? Blocked { get; set; }
}

public sealed class TenraiTitle
{
    public string? Type { get; set; }
    public string? Title { get; set; }
}

public sealed class TenraiDateRange
{
    public string? From { get; set; }
    public string? To { get; set; }
    public TenraiDateRangeParts? Prop { get; set; }
    public string? String { get; set; }
}

public sealed class TenraiDateRangeParts
{
    public TenraiDateParts? From { get; set; }
    public TenraiDateParts? To { get; set; }
}

public sealed class TenraiDateParts
{
    public int? Day { get; set; }
    public int? Month { get; set; }
    public int? Year { get; set; }
}

public sealed class TenraiBroadcast
{
    public string? Day { get; set; }
    public string? Time { get; set; }
    public string? Timezone { get; set; }
    public string? String { get; set; }
}

public sealed class TenraiReference
{
    public int MalId { get; set; }
    public string? Type { get; set; }
    public string? Name { get; set; }
    public string? Url { get; set; }
}

public sealed class TenraiLink
{
    public string? Name { get; set; }
    public string? Url { get; set; }
}

public sealed class TenraiEpisode
{
    public int MalId { get; set; }
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? TitleJapanese { get; set; }
    public string? TitleRomanji { get; set; }
    public int? Duration { get; set; }
    public DateTimeOffset? Aired { get; set; }
    public double? Score { get; set; }
    public bool Filler { get; set; }
    public bool Recap { get; set; }
    public string? Synopsis { get; set; }
    public int? Replies { get; set; }
    public string? ForumUrl { get; set; }
    public TenraiImages? Images { get; set; }
}
