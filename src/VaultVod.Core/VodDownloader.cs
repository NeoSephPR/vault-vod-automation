namespace VaultVod.Core;

public sealed record DownloadRequest(string Vod, string OutputFolder, string? Quality = null, bool Overwrite = false, bool WithTime = false);

public sealed class VodDownloader(IVodClient client, TimeZoneInfo timeZone, Action<string> log, Func<string, long?>? getFreeSpace = null)
{
    private readonly Func<string, long?> _getFreeSpace = getFreeSpace ?? GetFreeSpace;

    /// <returns>The full path of the finished file.</returns>
    public async Task<string> DownloadAsync(DownloadRequest request, CancellationToken cancellationToken = default)
    {
        var vodId = VodId.Parse(request.Vod);
        var vod = await client.GetInfoAsync(vodId, cancellationToken);

        if (vod.IsRecording)
        {
            throw new VodSkippedException($"\"{vod.Title}\" is still live, so the file would be cut short. Try again after the stream ends.");
        }

        var folder = Path.GetFullPath(request.OutputFolder);
        var finalPath = Path.Combine(folder, VodFileNamer.GetFileName(vod, timeZone, request.WithTime));

        // Checked before the download, because a VOD takes a long time and many gigabytes.
        if (File.Exists(finalPath) && !request.Overwrite)
        {
            throw new VodSkippedException(
                $"The file already exists: {finalPath}\n" +
                "If it is another part of the same stream, use --with-time to add the start time to the name. To replace the file, use --overwrite.");
        }

        log($"{vod.Title} ({vod.Length:h\\:mm\\:ss}{(vod.EstimatedBytes is { } size ? $", about {ToGigabytes(size)}" : "")})");

        Directory.CreateDirectory(folder);
        CheckFreeSpace(folder, vod.EstimatedBytes);

        log($"Saving to {finalPath}");

        // Everything unfinished stays in this folder. The final name appears only when the file is complete,
        // so an interrupted download can't be mistaken for a finished VOD.
        var workFolder = Path.Combine(folder, $".partial-{vodId}");
        DeleteWorkFolder(workFolder);
        Directory.CreateDirectory(workFolder);
        try
        {
            var partialPath = Path.Combine(workFolder, $"{vodId}.mp4");
            await client.DownloadAsync(vodId, partialPath, request.Quality, cancellationToken);

            if (new FileInfo(partialPath) is not { Exists: true, Length: > 0 })
            {
                throw new VodException("The download finished without producing a video.");
            }

            File.Move(partialPath, finalPath, request.Overwrite);
        }
        finally
        {
            DeleteWorkFolder(workFolder);
        }

        new DownloadRecord(folder).Add(vodId, Path.GetFileName(finalPath));
        return finalPath;
    }

    private void CheckFreeSpace(string folder, long? estimatedBytes)
    {
        // The downloaded parts and the video made from them exist at the same time.
        if (estimatedBytes * 2 is { } needed && _getFreeSpace(folder) is { } free && free < needed)
        {
            throw new VodException($"Not enough space in {folder}. This VOD needs about {ToGigabytes(needed)} while it downloads, and {ToGigabytes(free)} is free.");
        }
    }

    private static long? GetFreeSpace(string folder)
    {
        try
        {
            return new DriveInfo(OperatingSystem.IsWindows() ? Path.GetPathRoot(folder)! : folder).AvailableFreeSpace;
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return null; // For example a network folder, which has no drive letter.
        }
    }

    private static string ToGigabytes(long bytes) => FormattableString.Invariant($"{bytes / 1e9:0.0} GB");

    private void DeleteWorkFolder(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Don't hide the error that stopped the download.
            log($"Could not delete the unfinished files in {path}: {e.Message}");
        }
    }
}
