namespace VaultVod.Core;

/// <summary>A failure the user can act on. The message is shown as is, without a stack trace.</summary>
public sealed class VodException(string message, Exception? inner = null) : Exception(message, inner);
