using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VaultVod.Core;

/// <summary>Runs TwitchDownloaderCLI (https://github.com/lay295/TwitchDownloader). Written against version 1.56.5.</summary>
public sealed partial class TwitchDownloaderClient(IProcessRunner runner, string executable, string? ffmpegPath = null) : IVodClient
{
    [GeneratedRegex("(?<=[:,])BANDWIDTH=([0-9]+)")]
    private static partial Regex Bandwidth { get; }

    public async Task<VodInfo> GetInfoAsync(string vodId, CancellationToken cancellationToken)
    {
        var result = await runner.RunAsync(
            executable,
            ["info", "--id", vodId, "--format", "Raw", "--banner=false", "--log-level", "Warning,Error"],
            capture: true,
            cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new VodException($"TwitchDownloaderCLI could not read VOD {vodId} (exit code {result.ExitCode}).\n{FirstLines(result.Error + result.Output)}");
        }

        return ParseInfo(vodId, result.Output);
    }

    public async Task DownloadAsync(string vodId, string path, string? quality, CancellationToken cancellationToken)
    {
        // Without --temp-path, gigabytes of parts go to the system drive, wherever the output folder is.
        // Without --collision, the tool stops and waits for an answer when the file exists.
        List<string> arguments =
        [
            "videodownload", "--id", vodId, "--output", path, "--temp-path", Path.GetDirectoryName(path)!,
            "--collision", "Overwrite", "--banner=false",
        ];
        if (!string.IsNullOrWhiteSpace(quality))
        {
            arguments.AddRange(["--quality", quality]);
        }

        if (!string.IsNullOrWhiteSpace(ffmpegPath))
        {
            arguments.AddRange(["--ffmpeg-path", ffmpegPath]);
        }

        var result = await runner.RunAsync(executable, arguments, capture: false, cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new VodException($"TwitchDownloaderCLI could not download VOD {vodId} (exit code {result.ExitCode}). Its messages are above.");
        }
    }

    // The raw format prints the video JSON on one line, then the chapters JSON, then the playlist.
    // Warnings can come before it.
    private static VodInfo ParseInfo(string vodId, string output)
    {
        var json = output.Split('\n').Select(line => line.Trim().TrimStart('\uFEFF')).FirstOrDefault(line => line.StartsWith('{'))
            ?? throw UnexpectedOutput(null);

        try
        {
            using var document = JsonDocument.Parse(json);
            var video = document.RootElement.GetProperty("data").GetProperty("video");
            if (video.ValueKind == JsonValueKind.Null)
            {
                throw new VodException($"VOD {vodId} was not found. It may have expired or been deleted.");
            }

            var length = TimeSpan.FromSeconds(video.GetProperty("lengthSeconds").GetInt32());
            return new VodInfo(
                vodId,
                video.GetProperty("title").GetString() ?? "",
                video.GetProperty("createdAt").GetDateTimeOffset(),
                length,
                video.GetProperty("status").GetString() == "RECORDING",
                EstimateBytes(output, length));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw UnexpectedOutput(e);
        }
    }

    // The playlist lists each quality with its bits per second.
    private static long? EstimateBytes(string output, TimeSpan length)
    {
        var bitsPerSecond = Bandwidth.Matches(output).Select(match => long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)).DefaultIfEmpty().Max();
        return bitsPerSecond == 0 ? null : (long)(bitsPerSecond / 8.0 * length.TotalSeconds);
    }

    private static VodException UnexpectedOutput(Exception? inner) =>
        new("TwitchDownloaderCLI answered in a format this version doesn't know. Its output may have changed in an update.", inner);

    private static string FirstLines(string text) =>
        string.Join('\n', text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(3));
}
