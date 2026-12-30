namespace VaultVod.Cli;

/// <summary>
/// Defaults from appsettings.json. User secrets win over the file, and environment variables with the VAULTVOD_ prefix win over both.
/// </summary>
internal sealed class Settings
{
    public string Channel { get; init; } = "";

    /// <summary>These two belong in user secrets, never in appsettings.json, which is in the repository.</summary>
    public string TwitchClientId { get; init; } = "";
    public string TwitchClientSecret { get; init; } = "";

    public string OutputFolder { get; init; } = "";
    public string TimeZone { get; init; } = "America/Puerto_Rico";
    public string Quality { get; init; } = "";
    public string TwitchDownloaderPath { get; init; } = "TwitchDownloaderCLI";
    public string FfmpegPath { get; init; } = "";

    /// <summary>The configured folder, or "Vault VODs" inside the user's Videos folder.</summary>
    public string GetOutputFolder() => OutputFolder.Length > 0
        ? OutputFolder
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Vault VODs");
}
