namespace VaultVod.Core;

/// <summary>A failure the user can act on. The message is shown as is, without a stack trace.</summary>
public class VodException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Nothing went wrong, but this VOD can't or needn't be downloaded now.</summary>
public sealed class VodSkippedException(string message) : VodException(message);
