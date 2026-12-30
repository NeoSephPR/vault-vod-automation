using VaultVod.Core;

namespace VaultVod.Core.Tests;

public class TwitchDownloaderClientTests
{
    private const string Json =
        """{"data":{"video":{"title":"T\u014Dkon | Pt 1","thumbnailURLs":[],"createdAt":"2026-12-11T02:00:05Z","lengthSeconds":7384,"owner":null,"viewCount":3,"game":null,"description":null,"status":"RECORDED"}},"extensions":null}""";

    private readonly FakeRunner _runner = new();

    private Task<VodInfo> GetInfo() => new TwitchDownloaderClient(_runner, "tool").GetInfoAsync("42", default);

    [Fact]
    public async Task Reads_the_video_line_and_ignores_the_rest()
    {
        _runner.Result = new(0, $"\uFEFF[WARNING] - something\r\n{Json}\r\n{{\"data\":{{}}}}\r\n#EXT-X-STREAM-INF:BANDWIDTH=8000,AVERAGE-BANDWIDTH=99999\r\n#EXT-X-STREAM-INF:CODECS=\"x\",BANDWIDTH=4000", "");

        var vod = await GetInfo();

        Assert.Equal(new VodInfo("42", "Tōkon | Pt 1", new(2026, 12, 11, 2, 0, 5, TimeSpan.Zero), new(2, 3, 4), false, 7_384_000), vod);
        Assert.Equal("info --id 42 --format Raw --banner=false --log-level Warning,Error", _runner.CommandLine);
    }

    [Fact]
    public async Task Recognizes_a_stream_that_is_still_live()
    {
        _runner.Result = new(0, Json.Replace("RECORDED", "RECORDING"), "");
        var vod = await GetInfo();
        Assert.True(vod.IsRecording);
        Assert.Null(vod.EstimatedBytes);
    }

    [Theory]
    [InlineData(0, """{"data":{"video":null}}""", "not found")]
    [InlineData(0, """{"data":{"clip":{}}}""", "format")]
    [InlineData(0, "", "format")]
    [InlineData(1, "network down", "network down")]
    public async Task Explains_failures(int exitCode, string output, string expected)
    {
        _runner.Result = new(exitCode, output, "");
        Assert.Contains(expected, (await Assert.ThrowsAsync<VodException>(GetInfo)).Message);
    }

    [Fact]
    public async Task Passes_only_the_download_options_that_are_set()
    {
        await new TwitchDownloaderClient(_runner, "tool", "").DownloadAsync("42", "my dir/a.mp4", "", default);
        Assert.Equal("videodownload --id 42 --output my dir/a.mp4 --temp-path my dir --collision Overwrite --banner=false", _runner.CommandLine);

        await new TwitchDownloaderClient(_runner, "tool", "ff").DownloadAsync("42", "a.mp4", "720p60", default);
        Assert.EndsWith("--quality 720p60 --ffmpeg-path ff", _runner.CommandLine);
    }

    [Fact]
    public async Task Reports_a_failed_download()
    {
        _runner.Result = new(134, "", "");
        await Assert.ThrowsAsync<VodException>(() => new TwitchDownloaderClient(_runner, "tool").DownloadAsync("42", "a.mp4", null, default));
    }

    private sealed class FakeRunner : IProcessRunner
    {
        public ProcessResult Result { get; set; } = new(0, "", "");
        public string CommandLine { get; private set; } = "";

        public Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, bool capture, CancellationToken cancellationToken)
        {
            CommandLine = string.Join(' ', arguments);
            return Task.FromResult(Result);
        }
    }
}
