namespace VaultVod.Cli;

/// <summary>Defaults from appsettings.json. Environment variables with the VAULTVOD_ prefix win over the file.</summary>
internal sealed class Settings
{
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
