namespace VaultVod.Core;

/// <summary>Where VODs come from. Twitch has no official VOD download API, so the source must be replaceable.</summary>
public interface IVodClient
{
    Task<VodInfo> GetInfoAsync(string vodId, CancellationToken cancellationToken);

    /// <summary>Downloads to <paramref name="path"/>, replacing any file that is there. Temporary files go to the same folder.</summary>
    /// <param name="quality">For example <c>1080p60</c>. Null means the best available.</param>
    Task DownloadAsync(string vodId, string path, string? quality, CancellationToken cancellationToken);
}
