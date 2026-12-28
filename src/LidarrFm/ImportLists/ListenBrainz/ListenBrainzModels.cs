using System.Text.Json.Serialization;

namespace NzbDrone.Core.ImportLists.LidarrFm;

internal sealed class LidarrFmListenBrainzListenCountResponse
{
    [JsonPropertyName("payload")]
    public LidarrFmListenBrainzListenCountPayload? Payload { get; set; }
}

internal sealed class LidarrFmListenBrainzListenCountPayload
{
    [JsonPropertyName("count")]
    public long? Count { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsArtistsResponse
{
    [JsonPropertyName("payload")]
    public LidarrFmListenBrainzStatsArtistsPayload? Payload { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsArtistsPayload
{
    [JsonPropertyName("artists")]
    public List<LidarrFmListenBrainzStatsArtistDto>? Artists { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsArtistDto
{
    [JsonPropertyName("artist_mbid")]
    public string? ArtistMbid { get; set; }

    [JsonPropertyName("artist_name")]
    public string? ArtistName { get; set; }

    [JsonPropertyName("listen_count")]
    public long ListenCount { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsReleaseGroupsResponse
{
    [JsonPropertyName("payload")]
    public LidarrFmListenBrainzStatsReleaseGroupsPayload? Payload { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsReleaseGroupsPayload
{
    [JsonPropertyName("release_groups")]
    public List<LidarrFmListenBrainzStatsReleaseGroupDto>? ReleaseGroups { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsReleaseGroupDto
{
    [JsonPropertyName("artist_mbids")]
    public List<string>? ArtistMbids { get; set; }

    [JsonPropertyName("artist_name")]
    public string? ArtistName { get; set; }

    [JsonPropertyName("release_group_mbid")]
    public string? ReleaseGroupMbid { get; set; }

    [JsonPropertyName("release_group_name")]
    public string? ReleaseGroupName { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsRecordingsResponse
{
    [JsonPropertyName("payload")]
    public LidarrFmListenBrainzStatsRecordingsPayload? Payload { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsRecordingsPayload
{
    [JsonPropertyName("recordings")]
    public List<LidarrFmListenBrainzStatsRecordingDto>? Recordings { get; set; }
}

internal sealed class LidarrFmListenBrainzStatsRecordingDto
{
    [JsonPropertyName("artist_mbids")]
    public List<string>? ArtistMbids { get; set; }

    [JsonPropertyName("artist_name")]
    public string? ArtistName { get; set; }

    [JsonPropertyName("recording_mbid")]
    public string? RecordingMbid { get; set; }

    [JsonPropertyName("track_name")]
    public string? TrackName { get; set; }
}

internal sealed class LidarrFmListenBrainzListensResponse
{
    [JsonPropertyName("payload")]
    public LidarrFmListenBrainzListensPayload? Payload { get; set; }
}

internal sealed class LidarrFmListenBrainzListensPayload
{
    [JsonPropertyName("listens")]
    public List<LidarrFmListenBrainzListenDto>? Listens { get; set; }
}

internal sealed class LidarrFmListenBrainzListenDto
{
    [JsonPropertyName("track_metadata")]
    public LidarrFmListenBrainzTrackMetadataDto? TrackMetadata { get; set; }
}

internal sealed class LidarrFmListenBrainzFeedbackResponse
{
    [JsonPropertyName("feedback")]
    public List<LidarrFmListenBrainzFeedbackDto>? Feedback { get; set; }
}

internal sealed class LidarrFmListenBrainzFeedbackDto
{
    [JsonPropertyName("recording_mbid")]
    public string? RecordingMbid { get; set; }

    [JsonPropertyName("score")]
    public int Score { get; set; }

    [JsonPropertyName("track_metadata")]
    public LidarrFmListenBrainzTrackMetadataDto? TrackMetadata { get; set; }
}

internal sealed class LidarrFmListenBrainzTrackMetadataDto
{
    [JsonPropertyName("artist_name")]
    public string? ArtistName { get; set; }

    [JsonPropertyName("track_name")]
    public string? TrackName { get; set; }

    [JsonPropertyName("mbid_mapping")]
    public LidarrFmListenBrainzMbidMappingDto? MbidMapping { get; set; }

    [JsonPropertyName("additional_info")]
    public LidarrFmListenBrainzAdditionalInfoDto? AdditionalInfo { get; set; }
}

internal sealed class LidarrFmListenBrainzMbidMappingDto
{
    [JsonPropertyName("artist_mbids")]
    public List<string>? ArtistMbids { get; set; }

    [JsonPropertyName("recording_mbid")]
    public string? RecordingMbid { get; set; }

    [JsonPropertyName("release_mbid")]
    public string? ReleaseMbid { get; set; }
}

internal sealed class LidarrFmListenBrainzAdditionalInfoDto
{
    [JsonPropertyName("artist_mbids")]
    public List<string>? ArtistMbids { get; set; }
}

internal sealed class LidarrFmListenBrainzRadioEntryDto
{
    [JsonPropertyName("recording_mbid")]
    public string? RecordingMbid { get; set; }

    [JsonPropertyName("similar_artist_mbid")]
    public string? SimilarArtistMbid { get; set; }

    [JsonPropertyName("similar_artist_name")]
    public string? SimilarArtistName { get; set; }

    [JsonPropertyName("total_listen_count")]
    public long TotalListenCount { get; set; }
}

internal sealed class LidarrFmListenBrainzTopReleaseGroupEntryDto
{
    [JsonPropertyName("artist")]
    public LidarrFmListenBrainzPopularityArtistDto? Artist { get; set; }

    [JsonPropertyName("release")]
    public LidarrFmListenBrainzPopularityReleaseDto? Release { get; set; }
}

internal sealed class LidarrFmListenBrainzPopularityArtistDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }
}

internal sealed class LidarrFmListenBrainzPopularityReleaseDto
{
    [JsonPropertyName("release_group_mbid")]
    public string? ReleaseGroupMbid { get; set; }

    [JsonPropertyName("release_mbid")]
    public string? ReleaseMbid { get; set; }

    [JsonPropertyName("release_name")]
    public string? ReleaseName { get; set; }

    [JsonPropertyName("total_listen_count")]
    public long TotalListenCount { get; set; }
}

internal sealed class LidarrFmListenBrainzSeedArtist
{
    public string Name { get; init; } = string.Empty;
    public string? Mbid { get; init; }
}

/// <summary>
/// Represents a recommended album candidate from ListenBrainz prior to MusicBrainz/SkyHook verification.
/// </summary>
public sealed record LidarrFmRecommendedAlbumCandidate(
    string AlbumTitle,
    string? AlbumMbid,
    string ArtistName,
    string? ArtistMbid,
    int SimilarityOccurrences,
    int BestSimilarityRank);

/// <summary>
/// Represents a recommended album resolved to its canonical Lidarr MusicBrainz Release-Group ID and Artist MusicBrainz ID.
/// </summary>
public sealed record LidarrFmResolvedAlbum(
    string AlbumMusicBrainzId,
    string AlbumTitle,
    string ArtistMusicBrainzId,
    string ArtistName);

/// <summary>
/// MusicBrainz WS/2 Artist search response (/ws/2/artist/?query=...&fmt=json).
/// </summary>
internal sealed class LidarrFmMusicBrainzArtistSearchResponse
{
    [JsonPropertyName("artists")]
    public List<LidarrFmMusicBrainzArtistDto>? Artists { get; set; }
}

/// <summary>
/// MusicBrainz WS/2 Release lookup response (/ws/2/release/{mbid}?inc=release-groups+artists&fmt=json).
/// </summary>
internal sealed class LidarrFmMusicBrainzReleaseResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("release-group")]
    public LidarrFmMusicBrainzReleaseGroupDto? ReleaseGroup { get; set; }

    [JsonPropertyName("artist-credit")]
    public List<LidarrFmMusicBrainzArtistCreditDto>? ArtistCredit { get; set; }
}

/// <summary>
/// MusicBrainz WS/2 Release-Group search response (/ws/2/release-group/?query=...&fmt=json).
/// </summary>
internal sealed class LidarrFmMusicBrainzReleaseGroupSearchResponse
{
    [JsonPropertyName("release-groups")]
    public List<LidarrFmMusicBrainzReleaseGroupDto>? ReleaseGroups { get; set; }
}

internal sealed class LidarrFmMusicBrainzReleaseGroupDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("primary-type")]
    public string? PrimaryType { get; set; }

    [JsonPropertyName("secondary-types")]
    public List<string>? SecondaryTypes { get; set; }

    [JsonPropertyName("first-release-date")]
    public string? FirstReleaseDate { get; set; }

    [JsonPropertyName("artist-credit")]
    public List<LidarrFmMusicBrainzArtistCreditDto>? ArtistCredit { get; set; }
}

internal sealed class LidarrFmMusicBrainzArtistCreditDto
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("artist")]
    public LidarrFmMusicBrainzArtistDto? Artist { get; set; }
}

internal sealed class LidarrFmMusicBrainzArtistDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }
}
