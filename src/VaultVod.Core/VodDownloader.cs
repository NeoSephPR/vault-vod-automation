namespace VaultVod.Core;

public sealed record DownloadRequest(string Vod, string OutputFolder, string? Quality = null, bool Overwrite = false, bool WithTime = false);

public sealed class VodDownloader(IVodClient client, TimeZoneInfo timeZone, Action<string> log)
{
    /// <returns>The full path of the finished file.</returns>
    public async Task<string> DownloadAsync(DownloadRequest request, CancellationToken cancellationToken = default)
    {
        var vodId = VodId.Parse(request.Vod);
        var vod = await client.GetInfoAsync(vodId, cancellationToken);

        if (vod.IsRecording)
        {
            throw new VodException($"\"{vod.Title}\" is still live, so the file would be cut short. Try again after the stream ends.");
        }

        var finalPath = Path.GetFullPath(Path.Combine(request.OutputFolder, VodFileNamer.GetFileName(vod, timeZone, request.WithTime)));

        // Checked before the download, because a VOD takes a long time and many gigabytes.
        if (File.Exists(finalPath) && !request.Overwrite)
        {
            throw new VodException(
                $"The file already exists: {finalPath}\n" +
                "If it is another part of the same stream, use --with-time to add the start time to the name. To replace the file, use --overwrite.");
        }

        log($"{vod.Title} ({vod.Length:h\\:mm\\:ss})");
        log($"Saving to {finalPath}");

        Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

        // The final name appears only when the file is complete, so an interrupted download
        // can't be mistaken for a finished VOD.
        var partialPath = Path.ChangeExtension(finalPath, null) + $".{vodId}.partial.mp4";
        try
        {
            await client.DownloadAsync(vodId, partialPath, request.Quality, cancellationToken);

            if (new FileInfo(partialPath) is not { Exists: true, Length: > 0 })
            {
                throw new VodException("The download finished without producing a video.");
            }

            File.Move(partialPath, finalPath, request.Overwrite);
        }
        catch
        {
            TryDelete(partialPath);
            throw;
        }

        return finalPath;
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Don't hide the error that stopped the download.
            log($"Could not delete the incomplete file {path}: {e.Message}");
        }
    }
}
