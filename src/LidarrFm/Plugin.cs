using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("LidarrFm.Test")]

namespace NzbDrone.Core.Plugins;

/// <summary>
/// Lidarr plugin entry point for Lidarr.fm (ListenBrainz Recommended Albums).
/// </summary>
public sealed class LidarrFmPlugin : Plugin
{
    public const string DisplayName = "Lidarr.fm";
    public const string RepositoryOwner = "Connection-Refused";
    public const string RepositoryUrl = "https://github.com/Connection-Refused/Lidarr.fm";

    public override string Name => DisplayName;

    public override string Owner => RepositoryOwner;

    public override string GithubUrl => RepositoryUrl;
}
