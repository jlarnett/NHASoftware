using System.Net;
using System.Text.Json;
using NHA.Website.Software.Entities.Anime;
using NHA.Website.Software.Services.RepositoryPatternFoundationals;

namespace NHA.Website.Software.Services.Anime
{
    public class AnimeLeecher(IUnitOfWork unitOfWork, ILogger<AnimeLeecher> logger, HttpClient http) : IAnimeLeecher
    {
        private const string baseUrl = "https://api.tenrai.org/v1/anime";
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };


        public async Task LoadExternalAnime()
        {
            var currentAnime = (await unitOfWork.AnimePageRepository.GetAllAsync()).ToList();
            var existingEpisodes = (await unitOfWork.AnimeEpisodeRepository.GetAllAsync())
                .GroupBy(episode => episode.AnimePageId)
                .ToDictionary(group => group.Key, group => group.Select(episode => episode.EpisodeNumber).ToHashSet());
            var byMalId = currentAnime.Where(page => page.MalId.HasValue).ToDictionary(page => page.MalId!.Value);
            var seenIds = new HashSet<int>();
            var pageNumber = 1;
            bool hasMore;

            do
            {
                var response = await GetAsync<TenraiPage<TenraiAnime>>($"{baseUrl}?page={pageNumber}&limit=100&order_by=mal_id&sort=asc");
                if (response.Data is null || response.Pagination?.HasNextPage is null || (response.Data.Count == 0 && response.Pagination.HasNextPage == true))
                    throw new InvalidDataException($"Anime page {pageNumber} has invalid data or pagination.");

                var hasPendingChanges = false;
                foreach (var anime in response.Data)
                {
                    if (anime.MalId <= 0)
                        throw new InvalidDataException($"Anime page {pageNumber} contains an invalid MAL ID.");
                    if (!seenIds.Add(anime.MalId))
                        continue;

                    var name = FirstAvailableName(anime.TitleEnglish, anime.Title, anime.TitleJapanese);
                    if (string.IsNullOrEmpty(name))
                    {
                        logger.LogWarning("Skipping anime {MalId}: no title was supplied", anime.MalId);
                        continue;
                    }

                    var isNewAnime = false;
                    if (!byMalId.TryGetValue(anime.MalId, out var animePage))
                    {
                        var candidates = currentAnime.Where(page => !page.MalId.HasValue && DoesAnimePageMatch(page, anime)).ToList();
                        if (candidates.Count > 1 || (candidates.Count == 1 &&
                            (HasConflictingNames(candidates[0], anime) || !HasReliableName(candidates[0], anime))))
                        {
                            logger.LogWarning("Skipping anime {MalId}: existing title matches are ambiguous", anime.MalId);
                            continue;
                        }

                        animePage = candidates.SingleOrDefault();
                        if (animePage is null)
                        {
                            animePage = new AnimePage();
                            isNewAnime = true;
                            await unitOfWork.AnimePageRepository.AddAsync(animePage);
                            currentAnime.Add(animePage);
                        }
                        animePage.MalId = anime.MalId;
                        byMalId.Add(anime.MalId, animePage);
                        hasPendingChanges = true;
                    }

                    var streaming = await GetAsync<TenraiResponse<List<TenraiLink>>>($"{baseUrl}/{anime.MalId}/streaming");
                    if (streaming.Data is null)
                        throw new InvalidDataException($"Streaming data is missing for anime {anime.MalId}.");

                    hasPendingChanges |= MergeMetadata(animePage, anime, streaming.Data, name, isNewAnime);

                    var episodeNumbers = existingEpisodes.GetValueOrDefault(animePage.Id) ?? new HashSet<int>();
                    var episodePage = 1;
                    bool hasMoreEpisodes;
                    do
                    {
                        var episodes = await GetAsync<TenraiPage<TenraiEpisode>>($"{baseUrl}/{anime.MalId}/episodes?page={episodePage}");
                        if (episodes.Data is null || episodes.Pagination?.HasNextPage is null || (episodes.Data.Count == 0 && episodes.Pagination.HasNextPage == true))
                            throw new InvalidDataException($"Episode page {episodePage} has invalid data or pagination for anime {anime.MalId}.");
                        foreach (var episode in episodes.Data)
                        {
                            if (!episodeNumbers.Add(episode.MalId))
                                continue;
                            hasPendingChanges = true;
                            await unitOfWork.AnimeEpisodeRepository.AddAsync(new AnimeEpisode
                            {
                                AnimePage = animePage,
                                EpisodeName = episode.Title ?? string.Empty,
                                EpisodeNumber = episode.MalId,
                                EpisodeContainsFiller = episode.Filler
                            });
                        }
                        hasMoreEpisodes = episodes.Pagination.HasNextPage.Value;
                        episodePage++;
                    } while (hasMoreEpisodes);
                    if (animePage.Id != 0)
                        existingEpisodes[animePage.Id] = episodeNumbers;
                }

                var saved = await unitOfWork.CompleteAsync();
                if (hasPendingChanges && saved <= 0)
                    throw new InvalidOperationException($"Anime import could not save page {pageNumber}.");
                hasMore = response.Pagination.HasNextPage.Value;
                pageNumber++;
            } while (hasMore);
        }
        
        private async Task<T> GetAsync<T>(string url)
        {
            const int maxAttempts = 5;
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(600));
                HttpResponseMessage response;
                try
                {
                    response = await http.GetAsync(url);
                }
                catch (HttpRequestException ex) when (attempt < maxAttempts)
                {
                    logger.LogWarning(ex, "Tenrai request failed for {Url}; retrying attempt {Attempt}", url, attempt + 1);
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2));
                    continue;
                }

                using (response)
                {
                    if ((response.StatusCode == HttpStatusCode.TooManyRequests || response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                         response.StatusCode == HttpStatusCode.BadGateway || response.StatusCode == HttpStatusCode.GatewayTimeout) && attempt < maxAttempts)
                    {
                        var retryAfter = response.Headers.RetryAfter?.Delta;
                        if (retryAfter is null && response.Headers.RetryAfter?.Date is DateTimeOffset retryDate)
                            retryAfter = retryDate - DateTimeOffset.UtcNow;
                        var delay = retryAfter.GetValueOrDefault(TimeSpan.FromSeconds(attempt * 2));
                        logger.LogWarning("Tenrai returned {Status} for {Url}; retrying attempt {Attempt}", response.StatusCode, url, attempt + 1);
                        if (delay > TimeSpan.Zero)
                            await Task.Delay(delay);
                        continue;
                    }
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
                        ?? throw new InvalidDataException($"Tenrai returned an empty response for {url}.");
                }
            }
            throw new InvalidOperationException($"Tenrai request failed for {url}.");
        }

        private static bool MergeMetadata(AnimePage page, TenraiAnime anime, List<TenraiLink> streaming, string name, bool isNewAnime)
        {
            var changed = false;
            page.AnimeName = Merge(page.AnimeName, name, isNewAnime || string.IsNullOrWhiteSpace(page.AnimeName), ref changed);
            page.AnimeEnglishName = Merge(page.AnimeEnglishName, CleanAnimeName(anime.TitleEnglish), isNewAnime || string.IsNullOrWhiteSpace(page.AnimeEnglishName), ref changed);
            page.AnimeJapaneseName = Merge(page.AnimeJapaneseName, CleanAnimeName(anime.TitleJapanese), isNewAnime || string.IsNullOrWhiteSpace(page.AnimeJapaneseName), ref changed);
            page.AnimeSummary = Merge(page.AnimeSummary, anime.Synopsis ?? string.Empty, isNewAnime || string.IsNullOrWhiteSpace(page.AnimeSummary), ref changed);
            page.AnimeImageUrl = Merge(page.AnimeImageUrl, anime.Images?.Jpg?.LargeImageUrl ?? string.Empty, isNewAnime || string.IsNullOrWhiteSpace(page.AnimeImageUrl), ref changed);
            page.AnimeStatus = Merge(page.AnimeStatus, anime.Status, isNewAnime || string.IsNullOrWhiteSpace(page.AnimeStatus), ref changed);
            page.AnimeJikanScore = Merge(page.AnimeJikanScore, anime.Score, isNewAnime || !page.AnimeJikanScore.HasValue, ref changed);
            page.AnimeGenres = Merge(page.AnimeGenres, string.Join(';', anime.Genres.Select(genre => genre.Name)), isNewAnime || string.IsNullOrWhiteSpace(page.AnimeGenres), ref changed);
            page.AnimeBackground = Merge(page.AnimeBackground, anime.Background ?? string.Empty, isNewAnime || string.IsNullOrWhiteSpace(page.AnimeBackground), ref changed);
            page.TrailerUrl = Merge(page.TrailerUrl, anime.Trailer?.EmbedUrl ?? string.Empty, isNewAnime || string.IsNullOrWhiteSpace(page.TrailerUrl), ref changed);
            page.EpisodeCount = Merge(page.EpisodeCount, anime.Episodes ?? 1, isNewAnime || page.EpisodeCount <= 0, ref changed);
            page.Platforms = Merge(page.Platforms, string.Join(';', streaming.Select(link => link.Name)), isNewAnime || string.IsNullOrWhiteSpace(page.Platforms), ref changed);
            page.Type = Merge(page.Type, anime.Type, isNewAnime || string.IsNullOrWhiteSpace(page.Type), ref changed);
            page.EpisodeDuration = Merge(page.EpisodeDuration, anime.Duration, isNewAnime || string.IsNullOrWhiteSpace(page.EpisodeDuration), ref changed);
            page.Rating = Merge(page.Rating, anime.Rating, isNewAnime || string.IsNullOrWhiteSpace(page.Rating), ref changed);
            return changed;
        }

        private static T Merge<T>(T current, T incoming, bool shouldUpdate, ref bool changed)
        {
            if (!shouldUpdate || EqualityComparer<T>.Default.Equals(current, incoming))
                return current;

            changed = true;
            return incoming;
        }

        private static bool DoesAnimePageMatch(AnimePage page, TenraiAnime anime)
        {
            var existingNames = new[] { page.AnimeName, page.AnimeEnglishName, page.AnimeJapaneseName };
            var incomingNames = new[] { anime.Title, anime.TitleEnglish, anime.TitleJapanese };
            return existingNames.Any(existing => incomingNames.Any(incoming => NamesEqual(existing, incoming)));
        }

        private static bool HasReliableName(AnimePage page, TenraiAnime anime)
        {
            return NamesEqual(page.AnimeName, anime.Title) || NamesEqual(page.AnimeName, anime.TitleEnglish) ||
                   NamesEqual(page.AnimeEnglishName, anime.TitleEnglish);
        }

        private static bool HasConflictingNames(AnimePage page, TenraiAnime anime)
        {
            return NamesConflict(page.AnimeEnglishName, anime.TitleEnglish) ||
                   NamesConflict(page.AnimeJapaneseName, anime.TitleJapanese);
        }

        private static bool NamesConflict(string? existing, string? incoming)
        {
            return !string.IsNullOrWhiteSpace(existing) && !string.IsNullOrWhiteSpace(incoming) && !NamesEqual(existing, incoming);
        }

        private static bool NamesEqual(string? first, string? second)
        {
            return !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(second) &&
                   string.Equals(first.Trim(), second.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string FirstAvailableName(params string?[] names)
        {
            return names.FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))?.Trim() ?? string.Empty;
        }

        private static string CleanAnimeName(string? value)
        {
            return value?.Trim() ?? string.Empty;
        }
    }
}
