using System.Net;
using System.Text.Json;
using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Core.ImportLists.Exceptions;

namespace NzbDrone.Core.ImportLists.LidarrFm;

public interface ILidarrFmListenBrainzApiClient
{
    void ValidateConnection(LidarrFmImportListSettings settings);
    IReadOnlyList<LidarrFmRecommendedAlbumCandidate> FetchRecommendedAlbums(LidarrFmImportListSettings settings);
}

public class LidarrFmListenBrainzApiClient : ILidarrFmListenBrainzApiClient
{
    private const string UserAgent = "Lidarr.fm/2.0.0 (https://github.com/Connection-Refused/Lidarr.fm)";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly TimeSpan DefaultRateLimit = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan MusicBrainzMinInterval = TimeSpan.FromMilliseconds(1500);
    private static readonly object MusicBrainzRateLock = new();
    private static DateTime _lastMusicBrainzRequestUtc = DateTime.MinValue;

    private const int MusicBrainzMaxRetries = 2;

    private readonly IHttpClient _httpClient;
    private readonly Logger _logger;
    private readonly Action<TimeSpan> _delay;

    public LidarrFmListenBrainzApiClient(IHttpClient httpClient, Logger logger)
        : this(httpClient, logger, Thread.Sleep)
    {
    }

    internal LidarrFmListenBrainzApiClient(IHttpClient httpClient, Logger logger, Action<TimeSpan> delay)
    {
        _httpClient = httpClient;
        _logger = logger;
        _delay = delay;
    }

    public void ValidateConnection(LidarrFmImportListSettings settings)
    {
        var baseUrl = NormalizeBaseUrl(settings.BaseUrl, LidarrFmImportListSettings.DefaultListenBrainzBaseUrl);
        var encodedUser = Uri.EscapeDataString(settings.UserId.Trim());
        var request = BuildListenBrainzRequest(settings, $"{baseUrl}user/{encodedUser}/listen-count").Build();

        request.SuppressHttpError = true;
        var response = _httpClient.Execute(request);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new InvalidOperationException($"ListenBrainz user '{settings.UserId}' was not found.");
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new InvalidOperationException("ListenBrainz rejected the provided User Token.");
        }

        if (response.StatusCode != HttpStatusCode.OK)
        {
            var importResponse = new ImportListResponse(new ImportListRequest(request), response);
            throw new ImportListException(importResponse, "ListenBrainz API call resulted in unexpected HTTP status code [{0}]", response.StatusCode);
        }

        var parsed = JsonSerializer.Deserialize<LidarrFmListenBrainzListenCountResponse>(response.Content, JsonOptions);
        if (parsed?.Payload?.Count == null)
        {
            throw new InvalidOperationException("ListenBrainz returned an empty or unrecognized listen-count payload.");
        }
    }

    public IReadOnlyList<LidarrFmRecommendedAlbumCandidate> FetchRecommendedAlbums(LidarrFmImportListSettings settings)
    {
        var seedArtists = FetchSeedArtists(settings);
        if (seedArtists.Count == 0)
        {
            _logger.Debug("Lidarr.fm found no seed artists from ListenBrainz activity ({0}) for user '{1}'.",
                (LidarrFmActivitySource)settings.ActivitySource, settings.UserId);
            return Array.Empty<LidarrFmRecommendedAlbumCandidate>();
        }

        var similarArtistLists = new List<List<LidarrFmListenBrainzSeedArtist>>();
        var seenSeedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var similarFailureCount = 0;
        Exception? lastSimilarError = null;

        foreach (var seed in seedArtists)
        {
            var seedMbid = seed.Mbid;
            if (!IsValidMbid(seedMbid) && !string.IsNullOrWhiteSpace(seed.Name))
            {
                seedMbid = TryResolveArtistMbid(seed.Name, settings.MusicBrainzBaseUrl);
            }

            if (!IsValidMbid(seedMbid) || !seenSeedKeys.Add(seedMbid!))
            {
                continue;
            }

            if (seenSeedKeys.Count > settings.SeedLimit)
            {
                break;
            }

            var (similar, error) = FetchSimilarArtistsForArtist(settings, seedMbid!);
            if (error != null)
            {
                similarFailureCount++;
                lastSimilarError = error;
            }

            if (similar.Count > 0)
            {
                similarArtistLists.Add(similar);
            }
        }

        if (similarArtistLists.Count == 0 && similarFailureCount > 0)
        {
            throw new InvalidOperationException(
                $"All {similarFailureCount} ListenBrainz LB Radio similar-artist lookups failed for user '{settings.UserId}'. Last error: {lastSimilarError?.Message}",
                lastSimilarError);
        }

        var rankedArtists = GroupAndRankSimilarArtists(similarArtistLists);
        _logger.Debug("Lidarr.fm aggregated {0} unique recommended artists from ListenBrainz activity ({1}) for user '{2}'.",
            rankedArtists.Count, (LidarrFmActivitySource)settings.ActivitySource, settings.UserId);

        var candidates = new List<LidarrFmRecommendedAlbumCandidate>();
        var seenAlbumKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var topReleaseGroupFailureCount = 0;
        Exception? lastTopReleaseGroupError = null;

        foreach (var (artist, occurrences, bestRank) in rankedArtists)
        {
            if (candidates.Count >= settings.MaxRecommendedAlbums)
            {
                break;
            }

            if (!IsValidMbid(artist.Mbid))
            {
                continue;
            }

            var (topAlbums, error) = FetchTopReleaseGroupsForArtist(settings, artist.Mbid!);
            if (error != null)
            {
                topReleaseGroupFailureCount++;
                lastTopReleaseGroupError = error;
            }

            foreach (var entry in topAlbums.Take(Math.Max(1, settings.TopAlbumsPerArtist)))
            {
                var release = entry.Release;
                if (release == null || string.IsNullOrWhiteSpace(release.ReleaseName))
                {
                    continue;
                }

                var artistName = !string.IsNullOrWhiteSpace(entry.Artist?.Name)
                    ? entry.Artist!.Name!
                    : artist.Name;

                if (string.IsNullOrWhiteSpace(artistName))
                {
                    continue;
                }

                var dedupKey = !string.IsNullOrWhiteSpace(release.ReleaseGroupMbid)
                    ? release.ReleaseGroupMbid.Trim()
                    : $"{artistName.Trim()}::{release.ReleaseName.Trim()}";

                if (!seenAlbumKeys.Add(dedupKey))
                {
                    continue;
                }

                candidates.Add(new LidarrFmRecommendedAlbumCandidate(
                    AlbumTitle: release.ReleaseName.Trim(),
                    AlbumMbid: NullIfWhiteSpace(release.ReleaseGroupMbid),
                    ArtistName: artistName.Trim(),
                    ArtistMbid: NullIfWhiteSpace(artist.Mbid),
                    SimilarityOccurrences: occurrences,
                    BestSimilarityRank: bestRank));

                if (candidates.Count >= settings.MaxRecommendedAlbums)
                {
                    break;
                }
            }
        }

        if (candidates.Count == 0 && topReleaseGroupFailureCount > 0)
        {
            throw new InvalidOperationException(
                $"All {topReleaseGroupFailureCount} ListenBrainz top-release-groups lookups failed for user '{settings.UserId}'. Last error: {lastTopReleaseGroupError?.Message}",
                lastTopReleaseGroupError);
        }

        return candidates;
    }

    internal static HttpRequest BuildActivityRequest(LidarrFmImportListSettings settings, int? limitOverride = null)
    {
        var baseUrl = NormalizeBaseUrl(settings.BaseUrl, LidarrFmImportListSettings.DefaultListenBrainzBaseUrl);
        var encodedUser = Uri.EscapeDataString(settings.UserId.Trim());
        var count = limitOverride ?? settings.SeedLimit;
        var source = (LidarrFmActivitySource)settings.ActivitySource;

        var range = (LidarrFmTimePeriod)settings.TimePeriod switch
        {
            LidarrFmTimePeriod.LastWeek => "week",
            LidarrFmTimePeriod.LastMonth => "month",
            LidarrFmTimePeriod.LastThreeMonths => "quarter",
            LidarrFmTimePeriod.LastSixMonths => "half_yearly",
            LidarrFmTimePeriod.LastTwelveMonths => "year",
            _ => "all_time"
        };

        HttpRequestBuilder builder = source switch
        {
            LidarrFmActivitySource.TopArtists => BuildListenBrainzRequest(settings, $"{baseUrl}stats/user/{encodedUser}/artists")
                .AddQueryParam("range", range)
                .AddQueryParam("count", count),

            LidarrFmActivitySource.TopAlbums => BuildListenBrainzRequest(settings, $"{baseUrl}stats/user/{encodedUser}/release-groups")
                .AddQueryParam("range", range)
                .AddQueryParam("count", count),

            LidarrFmActivitySource.TopTracks => BuildListenBrainzRequest(settings, $"{baseUrl}stats/user/{encodedUser}/recordings")
                .AddQueryParam("range", range)
                .AddQueryParam("count", count),

            LidarrFmActivitySource.RecentTracks => BuildListenBrainzRequest(settings, $"{baseUrl}user/{encodedUser}/listens")
                .AddQueryParam("count", count),

            LidarrFmActivitySource.LovedTracks => BuildListenBrainzRequest(settings, $"{baseUrl}feedback/user/{encodedUser}/get-feedback")
                .AddQueryParam("score", "1")
                .AddQueryParam("metadata", "true")
                .AddQueryParam("count", count),

            _ => BuildListenBrainzRequest(settings, $"{baseUrl}stats/user/{encodedUser}/artists")
                .AddQueryParam("range", range)
                .AddQueryParam("count", count)
        };

        return builder.Build();
    }

    private List<LidarrFmListenBrainzSeedArtist> FetchSeedArtists(LidarrFmImportListSettings settings)
    {
        var request = BuildActivityRequest(settings);
        var httpResponse = ExecuteHttp(request, allowNoContent: true);
        if (httpResponse.StatusCode == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(httpResponse.Content))
        {
            return new List<LidarrFmListenBrainzSeedArtist>();
        }

        var source = (LidarrFmActivitySource)settings.ActivitySource;
        return source switch
        {
            LidarrFmActivitySource.TopArtists => ParseTopArtistsSeeds(httpResponse.Content),
            LidarrFmActivitySource.TopAlbums => ParseTopAlbumsSeeds(httpResponse.Content),
            LidarrFmActivitySource.TopTracks => ParseTopTracksSeeds(httpResponse.Content),
            LidarrFmActivitySource.RecentTracks => ParseRecentListensSeeds(httpResponse.Content),
            LidarrFmActivitySource.LovedTracks => ParseLovedTracksSeeds(httpResponse.Content),
            _ => ParseTopArtistsSeeds(httpResponse.Content)
        };
    }

    private static List<LidarrFmListenBrainzSeedArtist> ParseTopArtistsSeeds(string json)
    {
        var parsed = DeserializeOrThrow<LidarrFmListenBrainzStatsArtistsResponse>(json);
        return (parsed.Payload?.Artists ?? new List<LidarrFmListenBrainzStatsArtistDto>())
            .Where(a => !string.IsNullOrWhiteSpace(a.ArtistName) || IsValidMbid(a.ArtistMbid))
            .Select(a => new LidarrFmListenBrainzSeedArtist
            {
                Name = a.ArtistName?.Trim() ?? string.Empty,
                Mbid = NullIfWhiteSpace(a.ArtistMbid)
            })
            .ToList();
    }

    private static List<LidarrFmListenBrainzSeedArtist> ParseTopAlbumsSeeds(string json)
    {
        var parsed = DeserializeOrThrow<LidarrFmListenBrainzStatsReleaseGroupsResponse>(json);
        return (parsed.Payload?.ReleaseGroups ?? new List<LidarrFmListenBrainzStatsReleaseGroupDto>())
            .Select(rg => new LidarrFmListenBrainzSeedArtist
            {
                Name = rg.ArtistName?.Trim() ?? string.Empty,
                Mbid = NullIfWhiteSpace(rg.ArtistMbids?.FirstOrDefault(IsValidMbid))
            })
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) || IsValidMbid(a.Mbid))
            .ToList();
    }

    private static List<LidarrFmListenBrainzSeedArtist> ParseTopTracksSeeds(string json)
    {
        var parsed = DeserializeOrThrow<LidarrFmListenBrainzStatsRecordingsResponse>(json);
        return (parsed.Payload?.Recordings ?? new List<LidarrFmListenBrainzStatsRecordingDto>())
            .Select(rec => new LidarrFmListenBrainzSeedArtist
            {
                Name = rec.ArtistName?.Trim() ?? string.Empty,
                Mbid = NullIfWhiteSpace(rec.ArtistMbids?.FirstOrDefault(IsValidMbid))
            })
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) || IsValidMbid(a.Mbid))
            .ToList();
    }

    private static List<LidarrFmListenBrainzSeedArtist> ParseRecentListensSeeds(string json)
    {
        var parsed = DeserializeOrThrow<LidarrFmListenBrainzListensResponse>(json);
        return (parsed.Payload?.Listens ?? new List<LidarrFmListenBrainzListenDto>())
            .Where(l => l.TrackMetadata != null)
            .Select(l => ExtractSeedFromTrackMetadata(l.TrackMetadata!))
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) || IsValidMbid(a.Mbid))
            .ToList();
    }

    private static List<LidarrFmListenBrainzSeedArtist> ParseLovedTracksSeeds(string json)
    {
        var parsed = DeserializeOrThrow<LidarrFmListenBrainzFeedbackResponse>(json);
        return (parsed.Feedback ?? new List<LidarrFmListenBrainzFeedbackDto>())
            .Where(f => f.TrackMetadata != null)
            .Select(f => ExtractSeedFromTrackMetadata(f.TrackMetadata!))
            .Where(a => !string.IsNullOrWhiteSpace(a.Name) || IsValidMbid(a.Mbid))
            .ToList();
    }

    private static LidarrFmListenBrainzSeedArtist ExtractSeedFromTrackMetadata(LidarrFmListenBrainzTrackMetadataDto metadata)
    {
        var artistMbid = metadata.MbidMapping?.ArtistMbids?.FirstOrDefault(IsValidMbid)
                         ?? metadata.AdditionalInfo?.ArtistMbids?.FirstOrDefault(IsValidMbid);

        return new LidarrFmListenBrainzSeedArtist
        {
            Name = metadata.ArtistName?.Trim() ?? string.Empty,
            Mbid = NullIfWhiteSpace(artistMbid)
        };
    }

    private (List<LidarrFmListenBrainzSeedArtist> Artists, Exception? Error) FetchSimilarArtistsForArtist(LidarrFmImportListSettings settings, string seedArtistMbid)
    {
        var baseUrl = NormalizeBaseUrl(settings.BaseUrl, LidarrFmImportListSettings.DefaultListenBrainzBaseUrl);
        var request = BuildListenBrainzRequest(settings, $"{baseUrl}lb-radio/artist/{Uri.EscapeDataString(seedArtistMbid)}")
            .AddQueryParam("mode", "medium")
            .AddQueryParam("pop_begin", 0)
            .AddQueryParam("pop_end", 100)
            .AddQueryParam("max_similar_artists", settings.SimilarArtistsPerSeed)
            .AddQueryParam("max_recordings_per_artist", 1)
            .Build();

        try
        {
            var response = ExecuteHttp(request, allowNoContent: true);
            if (response.StatusCode == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(response.Content))
            {
                return (new List<LidarrFmListenBrainzSeedArtist>(), null);
            }

            EnsureJsonContent(response, "lb-radio/artist");

            var radioMap = JsonSerializer.Deserialize<Dictionary<string, List<LidarrFmListenBrainzRadioEntryDto>>>(response.Content, JsonOptions);
            if (radioMap == null || radioMap.Count == 0)
            {
                return (new List<LidarrFmListenBrainzSeedArtist>(), null);
            }

            var artists = new List<LidarrFmListenBrainzSeedArtist>();
            var seenMbids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var kvp in radioMap)
            {
                var firstEntry = kvp.Value?.FirstOrDefault();
                var similarMbid = NullIfWhiteSpace(firstEntry?.SimilarArtistMbid) ?? NullIfWhiteSpace(kvp.Key);
                var similarName = firstEntry?.SimilarArtistName?.Trim() ?? string.Empty;

                if (!IsValidMbid(similarMbid) ||
                    string.Equals(similarMbid, seedArtistMbid, StringComparison.OrdinalIgnoreCase) ||
                    !seenMbids.Add(similarMbid!))
                {
                    continue;
                }

                artists.Add(new LidarrFmListenBrainzSeedArtist
                {
                    Mbid = similarMbid,
                    Name = similarName
                });
            }

            return (artists, null);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to fetch similar artists from ListenBrainz LB Radio for artist MBID '{0}'.", seedArtistMbid);
            return (new List<LidarrFmListenBrainzSeedArtist>(), ex);
        }
    }

    private (List<LidarrFmListenBrainzTopReleaseGroupEntryDto> Entries, Exception? Error) FetchTopReleaseGroupsForArtist(LidarrFmImportListSettings settings, string artistMbid)
    {
        var baseUrl = NormalizeBaseUrl(settings.MusicBrainzBaseUrl, LidarrFmImportListSettings.DefaultMusicBrainzBaseUrl);
        var request = new HttpRequestBuilder($"{baseUrl}release-group")
            .AddQueryParam("artist", artistMbid)
            .AddQueryParam("type", "album")
            .AddQueryParam("limit", 25)
            .AddQueryParam("fmt", "json")
            .SetHeader("User-Agent", UserAgent)
            .WithRateLimit(MusicBrainzMinInterval.TotalSeconds)
            .Accept(HttpAccept.Json)
            .Build();

        try
        {
            var response = ExecuteMusicBrainzHttp(request, allowNoContent: true);
            if (response.StatusCode == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(response.Content))
            {
                return (new List<LidarrFmListenBrainzTopReleaseGroupEntryDto>(), null);
            }

            EnsureJsonContent(response, "musicbrainz/release-group");

            var parsed = JsonSerializer.Deserialize<LidarrFmMusicBrainzReleaseGroupSearchResponse>(response.Content, JsonOptions);
            var releaseGroups = (parsed?.ReleaseGroups ?? new List<LidarrFmMusicBrainzReleaseGroupDto>())
                .Where(rg => IsValidMbid(rg.Id) && !string.IsNullOrWhiteSpace(rg.Title))
                .ToList();

            // Prefer pure studio albums (no secondary types such as Live, Compilation, Remix, Demo, Soundtrack)
            // when available; otherwise fall back to whatever albums MusicBrainz returned.
            var studioAlbums = releaseGroups
                .Where(rg => rg.SecondaryTypes == null || rg.SecondaryTypes.Count == 0)
                .ToList();

            var selected = (studioAlbums.Count > 0 ? studioAlbums : releaseGroups)
                .OrderByDescending(rg => rg.FirstReleaseDate ?? string.Empty, StringComparer.Ordinal)
                .Select(rg => new LidarrFmListenBrainzTopReleaseGroupEntryDto
                {
                    Artist = new LidarrFmListenBrainzPopularityArtistDto
                    {
                        Name = rg.ArtistCredit?.FirstOrDefault()?.Name
                               ?? rg.ArtistCredit?.FirstOrDefault()?.Artist?.Name
                    },
                    Release = new LidarrFmListenBrainzPopularityReleaseDto
                    {
                        ReleaseGroupMbid = rg.Id,
                        ReleaseName = rg.Title
                    }
                })
                .ToList();

            return (selected, null);
        }
        catch (Exception ex)
        {
            _logger.Warn(ex, "Failed to fetch release groups from MusicBrainz for artist MBID '{0}'.", artistMbid);
            return (new List<LidarrFmListenBrainzTopReleaseGroupEntryDto>(), ex);
        }
    }

    private static void EnsureJsonContent(HttpResponse response, string endpointName)
    {
        var trimmed = response.Content?.TrimStart() ?? string.Empty;
        if (trimmed.StartsWith('<'))
        {
            throw new InvalidOperationException(
                $"ListenBrainz returned an HTML response (likely a bot/browser verification challenge) instead of JSON for '{endpointName}'.");
        }
    }

    private string? TryResolveArtistMbid(string artistName, string musicBrainzBaseUrl)
    {
        try
        {
            var baseUrl = NormalizeBaseUrl(musicBrainzBaseUrl, LidarrFmImportListSettings.DefaultMusicBrainzBaseUrl);
            var escapedArtist = artistName.Replace("\\", "\\\\").Replace("\"", "\\\"");
            var request = new HttpRequestBuilder($"{baseUrl}artist/")
                .AddQueryParam("query", $"artist:\"{escapedArtist}\"")
                .AddQueryParam("limit", "1")
                .AddQueryParam("fmt", "json")
                .SetHeader("User-Agent", UserAgent)
                .WithRateLimit(MusicBrainzMinInterval.TotalSeconds)
                .Accept(HttpAccept.Json)
                .Build();

            request.SuppressHttpError = true;
            var response = ExecuteMusicBrainzHttp(request, allowNoContent: true, throwOnError: false);
            if (response.StatusCode != HttpStatusCode.OK || string.IsNullOrWhiteSpace(response.Content))
            {
                return null;
            }

            var parsed = JsonSerializer.Deserialize<LidarrFmMusicBrainzArtistSearchResponse>(response.Content, JsonOptions);
            var mbid = parsed?.Artists?.FirstOrDefault(a => IsValidMbid(a.Id))?.Id;
            return NullIfWhiteSpace(mbid);
        }
        catch (Exception ex)
        {
            _logger.Debug(ex, "MusicBrainz artist MBID lookup failed for '{0}'.", artistName);
            return null;
        }
    }

    internal static List<(LidarrFmListenBrainzSeedArtist Artist, int Occurrences, int BestRank)> GroupAndRankSimilarArtists(
        IReadOnlyList<List<LidarrFmListenBrainzSeedArtist>> similarLists)
    {
        var map = new Dictionary<string, (LidarrFmListenBrainzSeedArtist Artist, int Occurrences, int BestRank)>(StringComparer.OrdinalIgnoreCase);

        foreach (var list in similarLists)
        {
            for (var rank = 0; rank < list.Count; rank++)
            {
                var candidate = list[rank];
                var name = candidate.Name.Trim();
                if (string.IsNullOrWhiteSpace(name) && !IsValidMbid(candidate.Mbid))
                {
                    continue;
                }

                var key = IsValidMbid(candidate.Mbid) ? candidate.Mbid! : name;

                if (map.TryGetValue(key, out var existing))
                {
                    var chosenArtist = string.IsNullOrWhiteSpace(existing.Artist.Name) && !string.IsNullOrWhiteSpace(candidate.Name)
                        ? candidate
                        : existing.Artist;

                    map[key] = (chosenArtist, existing.Occurrences + 1, Math.Min(existing.BestRank, rank));
                }
                else
                {
                    map[key] = (candidate, 1, rank);
                }
            }
        }

        return map.Values
            .OrderByDescending(x => x.Occurrences)
            .ThenBy(x => x.BestRank)
            .ThenBy(x => x.Artist.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static HttpRequestBuilder BuildListenBrainzRequest(LidarrFmImportListSettings settings, string url)
    {
        var builder = new HttpRequestBuilder(url)
            .SetHeader("User-Agent", UserAgent)
            .WithRateLimit(DefaultRateLimit.TotalSeconds)
            .Accept(HttpAccept.Json);

        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            builder.SetHeader("Authorization", $"Token {settings.ApiKey.Trim()}");
        }

        return builder;
    }

    private HttpResponse ExecuteMusicBrainzHttp(HttpRequest request, bool allowNoContent = false, bool throwOnError = true)
    {
        for (var attempt = 0; attempt <= MusicBrainzMaxRetries; attempt++)
        {
            WaitForMusicBrainzSlot();
            var httpResponse = _httpClient.Execute(request);

            if (httpResponse.StatusCode == HttpStatusCode.OK ||
                (allowNoContent && httpResponse.StatusCode == HttpStatusCode.NoContent))
            {
                return httpResponse;
            }

            if (httpResponse.StatusCode is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests &&
                attempt < MusicBrainzMaxRetries)
            {
                var backoff = TimeSpan.FromSeconds(2 * (attempt + 1));
                _logger.Debug("MusicBrainz returned HTTP {0}; backing off {1:0.0}s before retry {2}/{3}.",
                    (int)httpResponse.StatusCode, backoff.TotalSeconds, attempt + 1, MusicBrainzMaxRetries);
                _delay(backoff);
                continue;
            }

            if (!throwOnError)
            {
                return httpResponse;
            }

            var importResponse = new ImportListResponse(new ImportListRequest(request), httpResponse);
            throw new ImportListException(importResponse, "MusicBrainz API call resulted in unexpected HTTP status code [{0}]", httpResponse.StatusCode);
        }

        throw new InvalidOperationException("Unreachable MusicBrainz retry loop exit.");
    }

    private void WaitForMusicBrainzSlot()
    {
        TimeSpan wait;
        lock (MusicBrainzRateLock)
        {
            var now = DateTime.UtcNow;
            var elapsed = now - _lastMusicBrainzRequestUtc;
            wait = elapsed < MusicBrainzMinInterval ? MusicBrainzMinInterval - elapsed : TimeSpan.Zero;
            _lastMusicBrainzRequestUtc = wait > TimeSpan.Zero ? now + wait : now;
        }

        if (wait > TimeSpan.Zero)
        {
            _delay(wait);
        }
    }

    private HttpResponse ExecuteHttp(HttpRequest request, bool allowNoContent = false)
    {
        var httpResponse = _httpClient.Execute(request);
        if (httpResponse.StatusCode == HttpStatusCode.OK ||
            (allowNoContent && httpResponse.StatusCode == HttpStatusCode.NoContent))
        {
            return httpResponse;
        }

        var importResponse = new ImportListResponse(new ImportListRequest(request), httpResponse);
        throw new ImportListException(importResponse, "ListenBrainz API call resulted in unexpected HTTP status code [{0}]", httpResponse.StatusCode);
    }

    private static T DeserializeOrThrow<T>(string json)
    {
        var parsed = JsonSerializer.Deserialize<T>(json, JsonOptions);
        if (parsed == null)
        {
            throw new InvalidOperationException("Unable to deserialize ListenBrainz API JSON response.");
        }

        return parsed;
    }

    private static string NormalizeBaseUrl(string? url, string fallback)
    {
        var raw = fallback == LidarrFmImportListSettings.DefaultListenBrainzBaseUrl
            ? LidarrFmImportListSettings.NormalizeListenBrainzBaseUrl(url)
            : (string.IsNullOrWhiteSpace(url) ? fallback : url.Trim());
        return raw.TrimEnd('/') + "/";
    }

    private static bool IsValidMbid(string? mbid)
    {
        return !string.IsNullOrWhiteSpace(mbid) && Guid.TryParse(mbid, out _);
    }

    private static string? NullIfWhiteSpace(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
