using FluentValidation;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.ImportLists.LidarrFm;

public class LidarrFmImportListSettingsValidator : AbstractValidator<LidarrFmImportListSettings>
{
    public LidarrFmImportListSettingsValidator()
    {
        RuleFor(c => c.UserId)
            .NotEmpty()
            .WithMessage("ListenBrainz Username is required.");

        RuleFor(c => c.BaseUrl)
            .NotEmpty()
            .WithMessage("ListenBrainz API Base URL is required.");

        RuleFor(c => c.SeedLimit)
            .InclusiveBetween(1, 100)
            .WithMessage("Activity Seed Limit must be between 1 and 100.");

        RuleFor(c => c.SimilarArtistsPerSeed)
            .InclusiveBetween(1, 25)
            .WithMessage("Similar Artists per Seed must be between 1 and 25.");

        RuleFor(c => c.TopAlbumsPerArtist)
            .InclusiveBetween(1, 10)
            .WithMessage("Albums per Recommended Artist must be between 1 and 10.");

        RuleFor(c => c.MaxRecommendedAlbums)
            .InclusiveBetween(1, 100)
            .WithMessage("Max Recommended Albums must be between 1 and 100.");
    }
}

public class LidarrFmImportListSettings : IImportListSettings
{
    private static readonly LidarrFmImportListSettingsValidator Validator = new();

    public const string DefaultListenBrainzBaseUrl = "https://api.listenbrainz.org/1/";
    public const string DefaultMusicBrainzBaseUrl = "https://musicbrainz.org/ws/2/";
    private const string MaskedPrivacyValue = "********";
    private const string LegacyLastFmApiKey = "204c76646d6020eee36bbc51a2fcd810";

    private string _apiKey = string.Empty;
    private string _baseUrl = DefaultListenBrainzBaseUrl;
    private string _musicBrainzBaseUrl = DefaultMusicBrainzBaseUrl;

    public LidarrFmImportListSettings()
    {
        BaseUrl = DefaultListenBrainzBaseUrl;
        ApiKey = string.Empty;
        MusicBrainzBaseUrl = DefaultMusicBrainzBaseUrl;
        ActivitySource = (int)LidarrFmActivitySource.TopArtists;
        TimePeriod = (int)LidarrFmTimePeriod.LastThreeMonths;
        SeedLimit = 15;
        SimilarArtistsPerSeed = 5;
        TopAlbumsPerArtist = 2;
        MaxRecommendedAlbums = 20;
        NewArtistMonitorMode = (int)LidarrFmNewArtistMonitorMode.ThatAlbum;
    }

    [FieldDefinition(0, Label = "ListenBrainz Username", HelpText = "Your ListenBrainz account username to query listening activity and generate album recommendations from.", Placeholder = "your_listenbrainz_username")]
    public string UserId { get; set; } = string.Empty;

    [FieldDefinition(1, Label = "ListenBrainz User Token", Type = FieldType.Textbox, Privacy = PrivacyLevel.ApiKey, Advanced = true, HelpText = "Optional ListenBrainz User Token (from listenbrainz.org/settings). Public user stats and listens do not require a token.")]
    public string ApiKey
    {
        get => _apiKey;
        set
        {
            var trimmed = value?.Trim() ?? string.Empty;
            _apiKey = string.IsNullOrWhiteSpace(trimmed) ||
                      trimmed == MaskedPrivacyValue ||
                      string.Equals(trimmed, LegacyLastFmApiKey, StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : trimmed;
        }
    }

    [FieldDefinition(2, Label = "Activity Source", Type = FieldType.Select, SelectOptions = typeof(LidarrFmActivitySource), HelpText = "Which ListenBrainz user activity feed to analyze when generating album recommendations.")]
    public int ActivitySource { get; set; }

    [FieldDefinition(3, Label = "Activity Time Period", Type = FieldType.Select, SelectOptions = typeof(LidarrFmTimePeriod), HelpText = "Time period for Top Artists / Top Albums / Top Tracks activity queries.")]
    public int TimePeriod { get; set; }

    [FieldDefinition(4, Label = "Activity Seed Count", Type = FieldType.Number, HelpText = "Number of artists/albums/tracks from your ListenBrainz activity to use as recommendation seeds (1-100).")]
    public int SeedLimit { get; set; }

    [FieldDefinition(5, Label = "Similar Artists per Seed", Type = FieldType.Number, HelpText = "Number of similar artists to retrieve per seed item (1-25).")]
    public int SimilarArtistsPerSeed { get; set; }

    [FieldDefinition(6, Label = "Albums per Recommended Artist", Type = FieldType.Number, HelpText = "Maximum number of top albums to pull for each recommended artist (1-10).")]
    public int TopAlbumsPerArtist { get; set; }

    [FieldDefinition(7, Label = "Max Recommended Albums", Type = FieldType.Number, HelpText = "Maximum total recommended albums to process per sync run (1-100).")]
    public int MaxRecommendedAlbums { get; set; }

    [FieldDefinition(8, Label = "New Artist Monitoring", Type = FieldType.Select, SelectOptions = typeof(LidarrFmNewArtistMonitorMode), HelpText = "Monitoring behavior when a recommended album belongs to a NEW artist not yet in Lidarr. Existing artists in Lidarr are never modified.")]
    public int NewArtistMonitorMode { get; set; }

    [FieldDefinition(9, Label = "New Artist Quality Profile", Type = FieldType.QualityProfile, HelpText = "Quality Profile for new artists not yet in Lidarr (falls back to the list's Quality Profile if unset). Existing artists are never modified.")]
    public int NewArtistQualityProfileId { get; set; }

    [FieldDefinition(10, Label = "New Artist Metadata Profile", Type = FieldType.MetadataProfile, HelpText = "Metadata Profile for new artists not yet in Lidarr (falls back to the list's Metadata Profile if unset). Existing artists are never modified.")]
    public int NewArtistMetadataProfileId { get; set; }

    [FieldDefinition(11, Label = "New Artist Root Folder", Type = FieldType.RootFolder, HelpText = "Root Folder path for new artists not yet in Lidarr (falls back to the list's Root Folder if unset). Existing artists are never modified.")]
    public string NewArtistRootFolderPath { get; set; } = string.Empty;

    [FieldDefinition(12, Label = "ListenBrainz API URL", Type = FieldType.Url, Advanced = true, HelpText = "Base URL for ListenBrainz v1 API.")]
    public string BaseUrl
    {
        get => _baseUrl;
        set => _baseUrl = NormalizeListenBrainzBaseUrl(value);
    }

    internal static string NormalizeListenBrainzBaseUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DefaultListenBrainzBaseUrl;
        }

        var trimmed = value.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Host.Equals("audioscrobbler.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".audioscrobbler.com", StringComparison.OrdinalIgnoreCase)))
        {
            return DefaultListenBrainzBaseUrl;
        }

        return trimmed;
    }

    [FieldDefinition(13, Label = "MusicBrainz API URL", Type = FieldType.Url, Advanced = true, HelpText = "Base URL for MusicBrainz WS/2 API used to resolve artist or album MBIDs when needed.")]
    public string MusicBrainzBaseUrl
    {
        get => _musicBrainzBaseUrl;
        set => _musicBrainzBaseUrl = string.IsNullOrWhiteSpace(value) ? DefaultMusicBrainzBaseUrl : value.Trim();
    }

    public NzbDroneValidationResult Validate()
    {
        return new NzbDroneValidationResult(Validator.Validate(this));
    }
}

public enum LidarrFmActivitySource
{
    [FieldOption(Label = "Top Artists", Hint = "Recommend albums based on your most-played artists")]
    TopArtists = 0,

    [FieldOption(Label = "Top Albums", Hint = "Recommend albums based on the artists of your most-played release groups")]
    TopAlbums = 1,

    [FieldOption(Label = "Top Tracks", Hint = "Recommend albums based on the artists of your most-played recordings")]
    TopTracks = 2,

    [FieldOption(Label = "Recent Listens", Hint = "Recommend albums based on your recently scrobbled listens")]
    RecentTracks = 3,

    [FieldOption(Label = "Loved Tracks", Hint = "Recommend albums based on your loved recordings on ListenBrainz")]
    LovedTracks = 4
}

public enum LidarrFmTimePeriod
{
    [FieldOption(Label = "Overall")]
    Overall = 0,

    [FieldOption(Label = "Last 7 Days")]
    LastWeek = 1,

    [FieldOption(Label = "Last 1 Month")]
    LastMonth = 2,

    [FieldOption(Label = "Last 3 Months")]
    LastThreeMonths = 3,

    [FieldOption(Label = "Last 6 Months")]
    LastSixMonths = 4,

    [FieldOption(Label = "Last 12 Months")]
    LastTwelveMonths = 5
}

public enum LidarrFmNewArtistMonitorMode
{
    [FieldOption(Label = "Monitor That Album", Hint = "Monitor only the recommended album(s) for the new artist")]
    ThatAlbum = 0,

    [FieldOption(Label = "Monitor Existing Albums", Hint = "Monitor albums that already have files on disk")]
    ExistingAlbums = 1,

    [FieldOption(Label = "Monitor All Albums", Hint = "Monitor all albums for the new artist")]
    AllAlbums = 2,

    [FieldOption(Label = "Monitor Future Albums", Hint = "Monitor only future releases for the new artist")]
    FutureAlbums = 3
}
