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

## Use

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
| `OutputFolder` | `Vault VODs` in your Videos folder |
| `TimeZone` | `America/Puerto_Rico` |
| `Quality` | Best available |
| `TwitchDownloaderPath` | `TwitchDownloaderCLI`, found on the `PATH` |
| `FfmpegPath` | `ffmpeg`, found on the `PATH` |

## Design

```
VaultVod.Cli ──▶ VodDownloader ──▶ IVodClient ◀── TwitchDownloaderClient ──▶ TwitchDownloaderCLI
                       │
                       └──▶ VodFileNamer
```

- **Twitch has no official API for downloading VODs.** The work is done by TwitchDownloaderCLI, which runs as a separate process behind `IVodClient`. When Twitch changes something, the usual fix is to update that tool, not this code.
- **Dates use the streamer's time zone.** Twitch reports times in UTC. A stream that starts at 10 PM in Puerto Rico starts at 2 AM UTC the next day, so the UTC date would be wrong for every late stream.
- **Names are the same on every system.** Characters that Windows forbids are always removed, also on Linux. `|` becomes ` - `, because it separates the parts of a title.
- **A file with the final name is always complete.** The download goes to a `.partial.mp4` file, which is renamed at the end. A later step can watch the folder without picking up half a video.
- **Streams that are still live are refused**, because the file would end wherever the stream was at that moment.

## Tests

```
dotnet test
```

The tests use no network and need neither TwitchDownloaderCLI nor FFmpeg.
