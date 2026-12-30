namespace VaultVod.Core;

public sealed record VodInfo(string Id, string Title, DateTimeOffset CreatedAt, TimeSpan Length, bool IsRecording);
