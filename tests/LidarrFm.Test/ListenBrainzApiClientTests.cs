using System.Net;
using NLog;
using NzbDrone.Common.Http;
using NzbDrone.Core.ImportLists.LidarrFm;
using Xunit;

namespace LidarrFm.Test;

public class ListenBrainzApiClientTests
{
    [Fact]
    public void ValidateConnection_WhenUserExists_SucceedsAndSendsOptionalToken()
    {
        HttpRequest? capturedRequest = null;
        var httpClient = new FakeHttpClient(request =>
        {
            capturedRequest = request;
            return CreateJsonResponse(request, """{ "payload": { "count": 4210 } }""");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ApiKey = "my-secret-token"
        };

        client.ValidateConnection(settings);

        Assert.NotNull(capturedRequest);
        Assert.Contains("user/nick_lb/listen-count", capturedRequest!.Url.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Token my-secret-token", capturedRequest.Headers["Authorization"]);
    }

    [Fact]
    public void ValidateConnection_WhenUserNotFound_ThrowsInvalidOperationException()
    {
        var httpClient = new FakeHttpClient(request => CreateJsonResponse(request, """{ "error": "User not found" }""", HttpStatusCode.NotFound));
        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });

        var ex = Assert.Throws<InvalidOperationException>(() =>
            client.ValidateConnection(new LidarrFmImportListSettings { UserId = "missing_user" }));

        Assert.Contains("was not found", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateConnection_WhenLegacyLastFmSettingsProvided_FallsBackToListenBrainzDefaults()
    {
        HttpRequest? capturedRequest = null;
        var httpClient = new FakeHttpClient(request =>
        {
            capturedRequest = request;
            return CreateJsonResponse(request, """{ "payload": { "count": 4210 } }""");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "ohsnapword",
            BaseUrl = "https://ws.audioscrobbler.com/2.0/",
            ApiKey = "204c76646d6020eee36bbc51a2fcd810"
        };

        client.ValidateConnection(settings);

        Assert.NotNull(capturedRequest);
        Assert.Equal("https://api.listenbrainz.org/1/user/ohsnapword/listen-count", capturedRequest!.Url.ToString());
        Assert.False(capturedRequest.Headers.ContainsKey("Authorization"));
    }

    [Fact]
    public void FetchRecommendedAlbums_TopArtists_RanksSimilarArtistsAndReturnsTopReleaseGroups()
    {
        const string radioheadMbid = "a74b1b7f-71a5-4011-9441-d0b5e4122711";
        const string thomMbid = "8ed2e0b3-aa4c-4e13-bec3-dc739374d6b5";
        const string portisheadMbid = "8f6bd1e4-fbe1-4f50-aa9b-94c450ec0f11";
        const string massiveAttackMbid = "10adbe5e-a2c0-4bf3-8249-2b4cbf6e6ca8";
        const string mezzanineRgMbid = "4c2d1111-2222-3333-4444-555555555555";
        const string dummyRgMbid = "fb3760f0-831b-3c06-8e09-269c0a8b326c";

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("stats/user/nick_lb/artists", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "payload": {
                    "artists": [
                      { "artist_name": "Radiohead", "artist_mbid": "{{radioheadMbid}}", "listen_count": 300 },
                      { "artist_name": "Thom Yorke", "artist_mbid": "{{thomMbid}}", "listen_count": 120 }
                    ]
                  }
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{radioheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Contains("pop_begin=0", url, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("pop_end=100", url, StringComparison.OrdinalIgnoreCase);
                return CreateJsonResponse(request, $$"""
                {
                  "{{radioheadMbid}}": [
                    { "similar_artist_mbid": "{{radioheadMbid}}", "similar_artist_name": "Radiohead", "total_listen_count": 5000 },
                    { "similar_artist_mbid": "{{portisheadMbid}}", "similar_artist_name": "Portishead", "total_listen_count": 4000 }
                  ],
                  "{{portisheadMbid}}": [
                    { "similar_artist_mbid": "{{portisheadMbid}}", "similar_artist_name": "Portishead", "total_listen_count": 4000 }
                  ],
                  "{{massiveAttackMbid}}": [
                    { "similar_artist_mbid": "{{massiveAttackMbid}}", "similar_artist_name": "Massive Attack", "total_listen_count": 3500 }
                  ]
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{thomMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "{{massiveAttackMbid}}": [
                    { "similar_artist_mbid": "{{massiveAttackMbid}}", "similar_artist_name": "Massive Attack", "total_listen_count": 3500 }
                  ]
                }
                """);
            }

            if (url.Contains($"musicbrainz.org/ws/2/release-group", StringComparison.OrdinalIgnoreCase) &&
                url.Contains($"artist={massiveAttackMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "release-groups": [
                    {
                      "id": "{{mezzanineRgMbid}}",
                      "title": "Mezzanine",
                      "primary-type": "Album",
                      "secondary-types": [],
                      "first-release-date": "1998-04-20",
                      "artist-credit": [{ "name": "Massive Attack" }]
                    },
                    {
                      "id": "99999999-2222-3333-4444-555555555555",
                      "title": "Collected",
                      "primary-type": "Album",
                      "secondary-types": ["Compilation"],
                      "first-release-date": "2006-03-27",
                      "artist-credit": [{ "name": "Massive Attack" }]
                    }
                  ]
                }
                """);
            }

            if (url.Contains($"musicbrainz.org/ws/2/release-group", StringComparison.OrdinalIgnoreCase) &&
                url.Contains($"artist={portisheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "release-groups": [
                    {
                      "id": "{{dummyRgMbid}}",
                      "title": "Dummy",
                      "primary-type": "Album",
                      "secondary-types": [],
                      "first-release-date": "1994-08-22",
                      "artist-credit": [{ "name": "Portishead" }]
                    }
                  ]
                }
                """);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.TopArtists,
            TimePeriod = (int)LidarrFmTimePeriod.LastThreeMonths,
            SeedLimit = 5,
            SimilarArtistsPerSeed = 5,
            TopAlbumsPerArtist = 1,
            MaxRecommendedAlbums = 10
        };

        var results = client.FetchRecommendedAlbums(settings);

        Assert.Equal(2, results.Count);
        // Massive Attack was recommended by both seeds (Occurrences = 2), so Mezzanine comes first.
        Assert.Equal("Mezzanine", results[0].AlbumTitle);
        Assert.Equal("Massive Attack", results[0].ArtistName);
        Assert.Equal(mezzanineRgMbid, results[0].AlbumMbid);
        Assert.Equal(massiveAttackMbid, results[0].ArtistMbid);
        Assert.Equal(2, results[0].SimilarityOccurrences);

        Assert.Equal("Dummy", results[1].AlbumTitle);
        Assert.Equal("Portishead", results[1].ArtistName);
        Assert.Equal(dummyRgMbid, results[1].AlbumMbid);
    }

    [Fact]
    public void FetchRecommendedAlbums_RecentListens_ResolvesUnmappedArtistViaMusicBrainzFallback()
    {
        const string massiveAttackMbid = "10adbe5e-a2c0-4bf3-8249-2b4cbf6e6ca8";
        const string portisheadMbid = "8f6bd1e4-fbe1-4f50-aa9b-94c450ec0f11";
        const string dummyRgMbid = "fb3760f0-831b-3c06-8e09-269c0a8b326c";

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("user/nick_lb/listens", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, """
                {
                  "payload": {
                    "listens": [
                      {
                        "track_metadata": {
                          "artist_name": "Massive Attack",
                          "track_name": "Teardrop"
                        }
                      }
                    ]
                  }
                }
                """);
            }

            if (url.Contains("musicbrainz.org/ws/2/artist/", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "artists": [
                    { "id": "{{massiveAttackMbid}}", "name": "Massive Attack" }
                  ]
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{massiveAttackMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "{{portisheadMbid}}": [
                    { "similar_artist_mbid": "{{portisheadMbid}}", "similar_artist_name": "Portishead", "total_listen_count": 4000 }
                  ]
                }
                """);
            }

            if (url.Contains($"musicbrainz.org/ws/2/release-group", StringComparison.OrdinalIgnoreCase) &&
                url.Contains($"artist={portisheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "release-groups": [
                    {
                      "id": "{{dummyRgMbid}}",
                      "title": "Dummy",
                      "primary-type": "Album",
                      "secondary-types": [],
                      "first-release-date": "1994-08-22",
                      "artist-credit": [{ "name": "Portishead" }]
                    }
                  ]
                }
                """);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.RecentTracks,
            SeedLimit = 5,
            SimilarArtistsPerSeed = 5,
            TopAlbumsPerArtist = 1,
            MaxRecommendedAlbums = 5
        };

        var results = client.FetchRecommendedAlbums(settings);

        var album = Assert.Single(results);
        Assert.Equal("Dummy", album.AlbumTitle);
        Assert.Equal("Portishead", album.ArtistName);
        Assert.Equal(dummyRgMbid, album.AlbumMbid);
    }

    [Theory]
    [InlineData(LidarrFmActivitySource.TopArtists, LidarrFmTimePeriod.LastWeek, "stats/user/nick_lb/artists", "range=week")]
    [InlineData(LidarrFmActivitySource.TopAlbums, LidarrFmTimePeriod.LastThreeMonths, "stats/user/nick_lb/release-groups", "range=quarter")]
    [InlineData(LidarrFmActivitySource.TopTracks, LidarrFmTimePeriod.LastSixMonths, "stats/user/nick_lb/recordings", "range=half_yearly")]
    [InlineData(LidarrFmActivitySource.RecentTracks, LidarrFmTimePeriod.Overall, "user/nick_lb/listens", "count=15")]
    [InlineData(LidarrFmActivitySource.LovedTracks, LidarrFmTimePeriod.Overall, "feedback/user/nick_lb/get-feedback", "score=1")]
    public void BuildActivityRequest_BuildsExpectedEndpointAndQuery(
        LidarrFmActivitySource source,
        LidarrFmTimePeriod period,
        string expectedPath,
        string expectedQuery)
    {
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)source,
            TimePeriod = (int)period
        };

        var request = LidarrFmListenBrainzApiClient.BuildActivityRequest(settings);
        var url = request.Url.ToString();

        Assert.Contains(expectedPath, url, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(expectedQuery, url, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FetchRecommendedAlbums_WhenAllSimilarArtistLookupsFail_ThrowsInsteadOfReturningEmpty()
    {
        const string radioheadMbid = "a74b1b7f-71a5-4011-9441-d0b5e4122711";

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("stats/user/nick_lb/artists", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "payload": {
                    "artists": [
                      { "artist_name": "Radiohead", "artist_mbid": "{{radioheadMbid}}", "listen_count": 300 }
                    ]
                  }
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{radioheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, "{}", HttpStatusCode.BadRequest);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.TopArtists
        };

        var ex = Assert.Throws<InvalidOperationException>(() => client.FetchRecommendedAlbums(settings));
        Assert.Contains("similar-artist lookups failed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FetchRecommendedAlbums_WhenLbRadioReturnsHtmlChallenge_ThrowsClearError()
    {
        const string radioheadMbid = "a74b1b7f-71a5-4011-9441-d0b5e4122711";

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("stats/user/nick_lb/artists", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "payload": {
                    "artists": [
                      { "artist_name": "Radiohead", "artist_mbid": "{{radioheadMbid}}", "listen_count": 300 }
                    ]
                  }
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{radioheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                var headers = new HttpHeader { ContentType = "text/html" };
                return new HttpResponse(request, headers, "<!DOCTYPE html><html><title>Verifying your browser</title></html>", HttpStatusCode.OK);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.TopArtists
        };

        var ex = Assert.Throws<InvalidOperationException>(() => client.FetchRecommendedAlbums(settings));
        Assert.Contains("HTML response", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FetchRecommendedAlbums_WhenAllTopReleaseGroupLookupsFail_ThrowsInsteadOfReturningEmpty()
    {
        const string radioheadMbid = "a74b1b7f-71a5-4011-9441-d0b5e4122711";
        const string portisheadMbid = "8f6bd1e4-fbe1-4f50-aa9b-94c450ec0f11";

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("stats/user/nick_lb/artists", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "payload": {
                    "artists": [
                      { "artist_name": "Radiohead", "artist_mbid": "{{radioheadMbid}}", "listen_count": 300 }
                    ]
                  }
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{radioheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "{{portisheadMbid}}": [
                    { "similar_artist_mbid": "{{portisheadMbid}}", "similar_artist_name": "Portishead", "total_listen_count": 4000 }
                  ]
                }
                """);
            }

            if (url.Contains($"musicbrainz.org/ws/2/release-group", StringComparison.OrdinalIgnoreCase) &&
                url.Contains($"artist={portisheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, "", HttpStatusCode.ServiceUnavailable);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), _ => { });
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.TopArtists
        };

        var ex = Assert.Throws<InvalidOperationException>(() => client.FetchRecommendedAlbums(settings));
        Assert.Contains("top-release-groups lookups failed", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FetchRecommendedAlbums_WhenMusicBrainzReturns503Then200_RetriesAndSucceeds()
    {
        const string radioheadMbid = "a74b1b7f-71a5-4011-9441-d0b5e4122711";
        const string portisheadMbid = "8f6bd1e4-fbe1-4f50-aa9b-94c450ec0f11";
        const string dummyRgMbid = "fb3760f0-831b-3c06-8e09-269c0a8b326c";

        var mbAttempts = 0;
        var delays = new List<TimeSpan>();

        var httpClient = new FakeHttpClient(request =>
        {
            var url = request.Url.ToString();
            if (url.Contains("stats/user/nick_lb/artists", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "payload": {
                    "artists": [
                      { "artist_name": "Radiohead", "artist_mbid": "{{radioheadMbid}}", "listen_count": 300 }
                    ]
                  }
                }
                """);
            }

            if (url.Contains($"lb-radio/artist/{radioheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                return CreateJsonResponse(request, $$"""
                {
                  "{{portisheadMbid}}": [
                    { "similar_artist_mbid": "{{portisheadMbid}}", "similar_artist_name": "Portishead", "total_listen_count": 4000 }
                  ]
                }
                """);
            }

            if (url.Contains("musicbrainz.org/ws/2/release-group", StringComparison.OrdinalIgnoreCase) &&
                url.Contains($"artist={portisheadMbid}", StringComparison.OrdinalIgnoreCase))
            {
                mbAttempts++;
                if (mbAttempts == 1)
                {
                    return CreateJsonResponse(request, "", HttpStatusCode.ServiceUnavailable);
                }

                return CreateJsonResponse(request, $$"""
                {
                  "release-groups": [
                    {
                      "id": "{{dummyRgMbid}}",
                      "title": "Dummy",
                      "primary-type": "Album",
                      "secondary-types": [],
                      "first-release-date": "1994-08-22",
                      "artist-credit": [{ "name": "Portishead" }]
                    }
                  ]
                }
                """);
            }

            return CreateJsonResponse(request, "{}");
        });

        var client = new LidarrFmListenBrainzApiClient(httpClient, LogManager.GetCurrentClassLogger(), d => delays.Add(d));
        var settings = new LidarrFmImportListSettings
        {
            UserId = "nick_lb",
            ActivitySource = (int)LidarrFmActivitySource.TopArtists,
            TopAlbumsPerArtist = 1
        };

        var results = client.FetchRecommendedAlbums(settings);

        Assert.Equal(2, mbAttempts);
        Assert.Contains(delays, d => d >= TimeSpan.FromSeconds(2));
        var album = Assert.Single(results);
        Assert.Equal("Dummy", album.AlbumTitle);
    }

    internal static HttpResponse CreateJsonResponse(HttpRequest request, string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var headers = new HttpHeader
        {
            ContentType = "application/json"
        };
        return new HttpResponse(request, headers, json, statusCode);
    }
}
