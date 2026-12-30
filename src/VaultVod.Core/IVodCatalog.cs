namespace VaultVod.Core;

public interface IVodCatalog
{
    /// <summary>Every published past broadcast that is still on the channel.</summary>
    Task<IReadOnlyList<VodSummary>> GetPastBroadcastsAsync(string channel, CancellationToken cancellationToken);
}
