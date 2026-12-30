# vault-vod-automation

Downloads Twitch VODs and names each file after the stream's date and title:

```
2026-12-10 The Vault Faces the Truth - P3R Pt 56.mp4
```

Built for [Raf's Game Vault](https://www.twitch.tv/rafsgamevault). This is the first part of a larger pipeline: later versions will start on their own when a stream ends, upload the VOD to YouTube with an intro, and turn clips into vertical videos for TikTok.

## Setup

You need:

- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [TwitchDownloaderCLI](https://github.com/lay295/TwitchDownloader/releases) (written against version 1.56.5). Download the CLI zip for your system and extract it. On Linux and macOS, also run `chmod +x TwitchDownloaderCLI`.
- [FFmpeg](https://ffmpeg.org/download.html). If you don't have it, run `TwitchDownloaderCLI ffmpeg --download` in the folder where you extracted the CLI.

If either tool is not on your `PATH`, put its full path in `src/VaultVod.Cli/appsettings.json`. In JSON, a Windows backslash is written twice:

```json
"TwitchDownloaderPath": "C:\\Tools\\TwitchDownloaderCLI\\TwitchDownloaderCLI.exe",
"FfmpegPath": "C:\\Tools\\TwitchDownloaderCLI\\ffmpeg.exe"
```

### Access to your channel's list

Only the `all` command needs this. Twitch's API lists VODs for registered applications, so register one for yourself:

1. Turn on two-factor authentication for your Twitch account. Twitch requires it to register an application.
2. In the [Twitch developer console](https://dev.twitch.tv/console), open **Applications** and choose **Register Your Application**.
3. Pick any unique name, add `http://localhost` as the redirect URL (this tool doesn't use it), and choose the category that fits best. If it asks for a client type, select **Confidential**.
4. Open the application with **Manage**, copy the **Client ID**, then choose **New Secret** and copy the secret.
5. In Visual Studio, right-click the `VaultVod.Cli` project, choose **Manage User Secrets**, and save this:

```json
{
  "TwitchClientId": "your client ID",
  "TwitchClientSecret": "your client secret"
}
```

That file lives in your Windows profile, outside the repository. It is not encrypted, so treat it like a password. If the secret ever leaks, **New Secret** replaces it.

## Use

Download every past broadcast that is still on the channel:

```
dotnet run --project src/VaultVod.Cli -- all --dry-run
dotnet run --project src/VaultVod.Cli -- all
```

The first command only shows the list. Run the second one again whenever you like: it gets only the VODs that are new.

| Option of `all` | Meaning |
|---|---|
| `--dry-run` | Show what would be downloaded, and stop |
| `-c`, `--channel` | Another channel than the one in the settings |
| `-o`, `--output` | The folder to save to |
| `-q`, `--quality` | For example `1080p60`. The default is the best available |

Download one VOD:

```
dotnet run --project src/VaultVod.Cli -- https://www.twitch.tv/videos/123456789
```

| Option | Meaning |
|---|---|
| `-o`, `--output` | The folder to save to |
| `-q`, `--quality` | For example `1080p60`. The default is the best available |
| `--overwrite` | Replace the file if it already exists |
| `--with-time` | Add the start time, as in `2026-12-19 21-46 Title.mp4`. Use it when a stream dropped and Twitch split it into several VODs with the same title |

### Settings

The defaults are in `appsettings.json`. An environment variable with the `VAULTVOD_` prefix, such as `VAULTVOD_OutputFolder`, wins over the file, and a command line option wins over both.

| Setting | Default |
|---|---|
| `Channel` | `rafsgamevault` |
| `OutputFolder` | `Vault VODs` in your Videos folder |
| `TimeZone` | `America/Puerto_Rico` |
| `Quality` | Best available |
| `TwitchDownloaderPath` | `TwitchDownloaderCLI`, found on the `PATH` |
| `FfmpegPath` | `ffmpeg`, found on the `PATH` |

## Design

```
VaultVod.Cli ──▶ BulkDownloader ──▶ IVodCatalog ◀── HelixVodCatalog ──▶ Twitch API
      │                │
      └────────────────┴──▶ VodDownloader ──▶ IVodClient ◀── TwitchDownloaderClient ──▶ TwitchDownloaderCLI
                                  │
                                  └──▶ VodFileNamer, DownloadRecord
```

- **Twitch has no official API for downloading VODs.** The work is done by TwitchDownloaderCLI, which runs as a separate process behind `IVodClient`. When Twitch changes something, the usual fix is to update that tool, not this code.
- **Dates use the streamer's time zone.** Twitch reports times in UTC. A stream that starts at 10 PM in Puerto Rico starts at 2 AM UTC the next day, so the UTC date would be wrong for every late stream.
- **Names are the same on every system.** Characters that Windows forbids are always removed, also on Linux. `|` becomes ` - `, because it separates the parts of a title.
- **A file with the final name is always complete.** The download goes to a `.partial-<id>` folder next to it, and the video is moved out at the end. A later step can watch the folder without picking up half a video.
- **`downloaded-vods.txt` remembers what was downloaded.** It is in the output folder and holds the VOD ids. The videos can be renamed, moved or deleted, and the next `all` still won't get them again. To get one again, delete its line.
- **The oldest VODs go first**, because Twitch deletes them first. One VOD that fails doesn't stop the rest, and the next run tries it again.
- **Split streams get the start time in their names.** When a stream drops, Twitch keeps several VODs with the same date and title. `all` detects them by itself.
- **Disk space is checked before each VOD.** The downloaded parts and the finished video exist at the same time, so a VOD needs twice its size for a moment.
- **An application token is enough.** The API returns only published videos, so signing in as the channel's owner would give the same list.
- **Streams that are still live are refused**, because the file would end wherever the stream was at that moment.

## Tests

```
dotnet test
```

The tests use no network and need neither TwitchDownloaderCLI nor FFmpeg.
