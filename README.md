# Lidarr.fm (`Lidarr.Plugin.LidarrFm`)

A native C# Import List plugin for **Lidarr** (targeting Lidarr's `plugins` / `develop` plugin ecosystem) that connects to a user's **ListenBrainz** account, derives personalized album recommendations based on listening activity, verifies each album's canonical **MusicBrainz Release-Group ID**, and adds it to Lidarr with strict control over existing vs. new artists.

---

## Features

- **ListenBrainz Account Activity Integration**:
  - Connects to ListenBrainz using your **ListenBrainz Username** (no API key or user token required for public profiles; an optional **ListenBrainz User Token** can be provided in advanced settings).
  - Supports multiple user activity sources:
    - **Top Artists** (`/1/stats/user/{user}/artists`)
    - **Top Albums** (`/1/stats/user/{user}/release-groups`)
    - **Top Tracks** (`/1/stats/user/{user}/recordings`)
    - **Recent Listens** (`/1/user/{user}/listens`)
    - **Loved Tracks** (`/1/feedback/user/{user}/get-feedback?score=1`)
  - Ranks similar artists via ListenBrainz LB Radio (`/1/lb-radio/artist/{artist_mbid}`) by cross-seed frequency and similarity rank, then pulls top release groups (`/1/popularity/top-release-groups-for-artist/{artist_mbid}`).
- **MusicBrainz Release-Group ID Resolution**:
  - `LidarrFmMusicBrainzAlbumResolver` verifies Release-Group MBIDs directly via Lidarr SkyHook (`ISearchForNewAlbum`) and falls back to MusicBrainz WS/2 (`/ws/2/release/{mbid}` and `/ws/2/release-group/`) when needed.
- **Safe Existing Artist Handling**:
  - If a recommended album belongs to an artist **already in Lidarr**:
    - **None** of the existing artist's monitoring options (`Monitored`, `MonitorNewItems`), profiles (`QualityProfileId`, `MetadataProfileId`), root folder, tags, or existing albums' monitoring settings are modified.
    - If the recommended album is not yet in Lidarr's database for that artist, it is added using its MusicBrainz ID with `Monitored = false` and `SearchForNewAlbum = false`.
- **Configurable New Artist Profiles & Monitoring**:
  - If a recommended album belongs to a **new artist** not yet in Lidarr, you can configure:
    - **New Artist Quality Profile**
    - **New Artist Metadata Profile**
    - **New Artist Root Folder**
    - **New Artist Monitoring**:
      1. **Monitor That Album** (monitors only the recommended album(s))
      2. **Monitor Existing Albums** (monitors albums that already have files on disk)
      3. **Monitor All Albums** (monitors all albums by the new artist)
      4. **Monitor Future Albums** (monitors only future releases by the new artist)

---

## Installation & Configuration in Lidarr

1. Ensure your Lidarr instance is running a build with plugin support (`plugins` / `develop` >= `3.1.0`).
2. In Lidarr, navigate to **System -> Plugins**.
3. Paste `https://github.com/Connection-Refused/Lidarr.fm` into the GitHub URL box and click **Install** (or extract `Lidarr.Plugin.LidarrFm.net8.0.zip` into `<LidarrAppData>/plugins/Connection-Refused/Lidarr.fm/`).
4. Restart Lidarr.
5. Navigate to **Settings -> Import Lists**, click **+**, and select **ListenBrainz Recommended Albums (Lidarr.fm)**.
6. Enter your **ListenBrainz Username**, choose your desired **Activity Source**, **Time Period**, and **New Artist** profile/monitoring options, and click **Test** then **Save**.

---

## Building & Testing Locally

1. Prepare the verified Lidarr reference assemblies (`v3.1.3.4968`):
   - **Windows (PowerShell)**:
     ```powershell
     .\scripts\prepare-lidarr.ps1
     ```
   - **Linux / macOS (Python 3)**:
     ```bash
     python3 scripts/prepare-lidarr.py
     ```
2. Build and run unit tests:
   ```powershell
   dotnet test .\Lidarr.fm.sln -c Release
   ```
3. The compiled plugin package will be output to:
   `_temp/bin/Release/LidarrFm/Lidarr.Plugin.LidarrFm.net8.0.zip`
