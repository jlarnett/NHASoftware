using NHA.Website.Software.Entities.Anime;

namespace NHA.Website.Software.Views.Shared;

public record AnimePreviewListVm(IReadOnlyList<AnimePage> Items, bool UseJapaneseNames = false);
