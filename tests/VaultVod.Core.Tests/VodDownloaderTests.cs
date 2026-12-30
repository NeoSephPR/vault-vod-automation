using VaultVod.Core;

namespace VaultVod.Core.Tests;

public sealed class VodDownloaderTests : IDisposable
{
    private const string FileName = "2026-12-10 The Vault - Pt 1.mp4";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly FakeClient _client = new();
    private long? _freeSpace;

    private string FinalPath => Path.Combine(_folder, FileName);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private Task<string> Download(bool overwrite = false) =>
        new VodDownloader(_client, TimeZoneInfo.FindSystemTimeZoneById("America/Puerto_Rico"), _ => { }, _ => _freeSpace)
            .DownloadAsync(new DownloadRequest("https://www.twitch.tv/videos/42", _folder, Overwrite: overwrite));

    [Fact]
    public async Task Creates_the_folder_and_saves_the_named_file()
    {
        Assert.Equal(FinalPath, await Download());
        Assert.Equal("video", File.ReadAllText(FinalPath));
        Assert.Equal([DownloadRecord.FileName, FileName], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).OrderDescending(StringComparer.Ordinal));
        Assert.Equal(["42"], new DownloadRecord(_folder).ReadIds());
    }

    [Fact]
    public async Task Keeps_an_existing_file_and_does_not_download_again()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FinalPath, "old");

        await Assert.ThrowsAsync<VodSkippedException>(() => Download());

        Assert.Equal("old", File.ReadAllText(FinalPath));
        Assert.Equal(0, _client.Downloads);
    }

    [Fact]
    public async Task Replaces_an_existing_file_when_asked()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FinalPath, "old");

        await Download(overwrite: true);

        Assert.Equal("video", File.ReadAllText(FinalPath));
    }

    [Fact]
    public async Task A_failed_replacement_keeps_the_old_file_and_leaves_no_partial_one()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FinalPath, "old");
        _client.Fails = true;

        await Assert.ThrowsAsync<VodException>(() => Download(overwrite: true));

        Assert.Equal("old", File.ReadAllText(Assert.Single(Directory.GetFileSystemEntries(_folder))));
    }

    [Fact]
    public async Task Refuses_a_stream_that_is_still_live()
    {
        _client.IsRecording = true;
        await Assert.ThrowsAsync<VodSkippedException>(() => Download());
        Assert.Equal(0, _client.Downloads);
    }

    [Theory]
    [InlineData(1999L, false)]
    [InlineData(2000L, true)]
    [InlineData(null, true)] // unknown
    public async Task Needs_room_for_the_parts_and_the_video(long? freeSpace, bool downloads)
    {
        _freeSpace = freeSpace;

        var error = await Record.ExceptionAsync(() => Download());

        Assert.Equal(downloads, error is null);
        Assert.Equal(downloads ? 1 : 0, _client.Downloads);
    }

    private sealed class FakeClient : IVodClient
    {
        public bool IsRecording { get; set; }
        public bool Fails { get; set; }
        public int Downloads { get; private set; }

        public Task<VodInfo> GetInfoAsync(string vodId, CancellationToken cancellationToken) =>
            Task.FromResult(new VodInfo(vodId, "The Vault | Pt 1", new(2026, 12, 11, 2, 0, 0, TimeSpan.Zero), TimeSpan.FromHours(2), IsRecording, EstimatedBytes: 1000));

        public Task DownloadAsync(string vodId, string path, string? quality, CancellationToken cancellationToken)
        {
            Downloads++;
            File.WriteAllText(path, "video");
            return Fails ? throw new VodException("failed") : Task.CompletedTask;
        }
    }
}
