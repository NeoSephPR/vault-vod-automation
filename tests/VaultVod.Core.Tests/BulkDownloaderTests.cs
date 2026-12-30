using VaultVod.Core;

namespace VaultVod.Core.Tests;

public sealed class BulkDownloaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly FakeTwitch _twitch = new();

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private Task<BulkResult> Run()
    {
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Puerto_Rico");
        return new BulkDownloader(_twitch, new VodDownloader(_twitch, timeZone, _ => { }), timeZone, _ => { }).DownloadAllAsync("vault", _folder);
    }

    private IEnumerable<string?> Videos => Directory.GetFiles(_folder, "*.mp4").Select(Path.GetFileName).Order(StringComparer.Ordinal);

    [Fact]
    public async Task Downloads_the_oldest_first_and_adds_the_time_only_to_split_streams()
    {
        _twitch.Add("3", "Finale", "2026-12-20T01:46:50Z");
        _twitch.Add("2", "FINALE", "2026-12-20T00:55:56Z"); // Windows treats both titles as the same file name
        _twitch.Add("1", "Pt 64", "2026-12-18T01:59:13Z");

        var result = await Run();

        Assert.Equal(3, result.Downloaded);
        Assert.Equal(["1", "2", "3"], _twitch.Downloads);
        Assert.Equal(["2026-12-17 Pt 64.mp4", "2026-12-19 20-55 FINALE.mp4", "2026-12-19 21-46 Finale.mp4"], Videos);
    }

    [Fact]
    public async Task A_second_run_gets_only_what_is_new_even_after_files_were_moved()
    {
        _twitch.Add("1", "Pt 1", "2026-12-18T02:00:00Z");
        await Run();
        File.Delete(Path.Combine(_folder, "2026-12-17 Pt 1.mp4"));
        _twitch.Add("2", "Pt 2", "2026-12-20T02:00:00Z");

        var result = await Run();

        Assert.Equal((1, 1), (result.Downloaded, result.AlreadyDownloaded));
        Assert.Equal(["2026-12-19 Pt 2.mp4"], Videos);
    }

    [Fact]
    public async Task One_failure_does_not_stop_the_rest_and_is_tried_again_next_time()
    {
        _twitch.Add("1", "Broken", "2026-12-18T02:00:00Z");
        _twitch.Add("2", "Live", "2026-12-19T02:00:00Z");
        _twitch.Add("3", "Good", "2026-12-20T02:00:00Z");
        _twitch.Broken = "1";
        _twitch.Live = "2";

        var result = await Run();

        Assert.Equal(1, result.Downloaded);
        Assert.Equal(["2026-12-17 Broken.mp4"], result.Failed);
        Assert.Equal(["2026-12-18 Live.mp4"], result.Skipped);

        _twitch.Broken = _twitch.Live = null;
        var second = await Run();
        Assert.Equal((2, 1), (second.Downloaded, second.AlreadyDownloaded));
    }

    private sealed class FakeTwitch : IVodCatalog, IVodClient
    {
        private readonly List<VodSummary> _vods = [];

        public string? Broken { get; set; }
        public string? Live { get; set; }
        public List<string> Downloads { get; } = [];

        public void Add(string id, string title, string createdAt) =>
            _vods.Add(new VodSummary(id, title, DateTimeOffset.Parse(createdAt), TimeSpan.FromHours(1)));

        public Task<IReadOnlyList<VodSummary>> GetPastBroadcastsAsync(string channel, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<VodSummary>>(_vods);

        public Task<VodInfo> GetInfoAsync(string vodId, CancellationToken cancellationToken)
        {
            var vod = _vods.Single(v => v.Id == vodId);
            return Task.FromResult(new VodInfo(vod.Id, vod.Title, vod.CreatedAt, vod.Length, vodId == Live));
        }

        public Task DownloadAsync(string vodId, string path, string? quality, CancellationToken cancellationToken)
        {
            if (vodId == Broken)
            {
                throw new VodException("broken");
            }

            Downloads.Add(vodId);
            File.WriteAllText(path, "video");
            return Task.CompletedTask;
        }
    }
}
