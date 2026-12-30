namespace VaultVod.Core;

public record VodSummary(string Id, string Title, DateTimeOffset CreatedAt, TimeSpan Length);

/// <param name="EstimatedBytes">The size at the best quality, or null when it is unknown.</param>
public sealed record VodInfo(string Id, string Title, DateTimeOffset CreatedAt, TimeSpan Length, bool IsRecording, long? EstimatedBytes = null)
    : VodSummary(Id, Title, CreatedAt, Length);
