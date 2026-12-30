namespace VaultVod.Core;

public sealed record PlannedVod(VodSummary Vod, string FileName, bool WithTime, bool AlreadyDownloaded);

public sealed record BulkResult(int Downloaded, int AlreadyDownloaded, IReadOnlyList<string> Skipped, IReadOnlyList<string> Failed);

/// <summary>Downloads every past broadcast of a channel that isn't in the folder's record yet.</summary>
public sealed class BulkDownloader(IVodCatalog catalog, VodDownloader downloader, TimeZoneInfo timeZone, Action<string> log)
{
    /// <returns>The channel's VODs, oldest first, because Twitch deletes the oldest ones first.</returns>
    public async Task<IReadOnlyList<PlannedVod>> PlanAsync(string channel, string outputFolder, CancellationToken cancellationToken = default)
    {
        var vods = await catalog.GetPastBroadcastsAsync(channel, cancellationToken);
        var downloaded = new DownloadRecord(outputFolder).ReadIds();

        // A stream that dropped is several VODs with the same date and title. Only those get the start time in the name.
        var countByName = vods
            .GroupBy(vod => VodFileNamer.GetFileName(vod, timeZone), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        return vods
            .OrderBy(vod => vod.CreatedAt)
            .Select(vod =>
            {
                var withTime = countByName[VodFileNamer.GetFileName(vod, timeZone)] > 1;
                return new PlannedVod(vod, VodFileNamer.GetFileName(vod, timeZone, withTime), withTime, downloaded.Contains(vod.Id));
            })
            .ToList();
    }

    public async Task<BulkResult> DownloadAllAsync(string channel, string outputFolder, string? quality = null, CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(channel, outputFolder, cancellationToken);
        var pending = plan.Where(item => !item.AlreadyDownloaded).ToList();
        var downloaded = 0;
        var skipped = new List<string>();
        var failed = new List<string>();

        log($"{plan.Count} VODs on {channel}, {plan.Count - pending.Count} already downloaded.");

        foreach (var (index, item) in pending.Index())
        {
            log($"\n[{index + 1}/{pending.Count}]");
            try
            {
                await downloader.DownloadAsync(new DownloadRequest(item.Vod.Id, outputFolder, quality, WithTime: item.WithTime), cancellationToken);
                downloaded++;
            }
            catch (VodSkippedException e)
            {
                log(e.Message);
                skipped.Add(item.FileName);
            }
            catch (Exception e) when (e is VodException or IOException or UnauthorizedAccessException)
            {
                // One broken VOD must not stop the others from being saved before they expire.
                log(e.Message);
                failed.Add(item.FileName);
            }
        }

        return new BulkResult(downloaded, plan.Count - pending.Count, skipped, failed);
    }
}
