using System.CommandLine;
using System.Text;
using Microsoft.Extensions.Configuration;
using VaultVod.Cli;
using VaultVod.Core;

Console.OutputEncoding = Encoding.UTF8; // Stream titles have emoji.

var outputOption = new Option<string?>("--output", "-o") { Description = "The folder to save to." };
var qualityOption = new Option<string?>("--quality", "-q") { Description = "For example 1080p60. The default is the best available." };

var vodArgument = new Argument<string>("vod") { Description = "The VOD's link or its number." };
var overwriteOption = new Option<bool>("--overwrite") { Description = "Replace the file if it already exists." };
var withTimeOption = new Option<bool>("--with-time") { Description = "Add the start time to the name, for a stream that was split into several VODs." };

var channelOption = new Option<string?>("--channel", "-c") { Description = "The Twitch channel. The default is the one in the settings." };
var dryRunOption = new Option<bool>("--dry-run") { Description = "Show what would be downloaded, and stop." };

var allCommand = new Command("all", "Downloads every past broadcast of the channel that wasn't downloaded before.")
{
    outputOption, qualityOption, channelOption, dryRunOption,
};
allCommand.SetAction((parseResult, cancellationToken) => RunAsync(async (settings, timeZone, downloader) =>
{
    if (settings.TwitchClientId.Length == 0 || settings.TwitchClientSecret.Length == 0)
    {
        throw new VodException("Listing a channel needs a Twitch client ID and client secret in your user secrets. The README has the steps.");
    }

    using var http = new HttpClient();
    var catalog = new HelixVodCatalog(http, settings.TwitchClientId, settings.TwitchClientSecret);
    var bulk = new BulkDownloader(catalog, downloader, timeZone, Console.WriteLine);
    var channel = parseResult.GetValue(channelOption) ?? settings.Channel;
    var folder = parseResult.GetValue(outputOption) ?? settings.GetOutputFolder();

    if (parseResult.GetValue(dryRunOption))
    {
        foreach (var item in await bulk.PlanAsync(channel, folder, cancellationToken))
        {
            Console.WriteLine($"{(item.AlreadyDownloaded ? "have" : "get "),-4}  {item.Vod.Length:hh\\:mm\\:ss}  {item.FileName}");
        }

        return 0;
    }

    var result = await bulk.DownloadAllAsync(channel, folder, parseResult.GetValue(qualityOption) ?? settings.Quality, cancellationToken);

    Console.WriteLine($"\nDownloaded {result.Downloaded}, already had {result.AlreadyDownloaded}, skipped {result.Skipped.Count}, failed {result.Failed.Count}.");
    foreach (var name in result.Skipped)
    {
        Console.WriteLine($"  Skipped: {name}");
    }

    foreach (var name in result.Failed)
    {
        Console.WriteLine($"  Failed: {name}");
    }

    return result.Failed.Count == 0 ? 0 : 1;
}));

var rootCommand = new RootCommand("Downloads Twitch VODs and names them after the stream's date and title.")
{
    vodArgument, outputOption, qualityOption, overwriteOption, withTimeOption, allCommand,
};
rootCommand.SetAction((parseResult, cancellationToken) => RunAsync(async (settings, _, downloader) =>
{
    var path = await downloader.DownloadAsync(
        new DownloadRequest(
            parseResult.GetRequiredValue(vodArgument),
            parseResult.GetValue(outputOption) ?? settings.GetOutputFolder(),
            parseResult.GetValue(qualityOption) ?? settings.Quality,
            parseResult.GetValue(overwriteOption),
            parseResult.GetValue(withTimeOption)),
        cancellationToken);

    Console.WriteLine($"Done: {path}");
    return 0;
}));

return await rootCommand.Parse(args).InvokeAsync();

static async Task<int> RunAsync(Func<Settings, TimeZoneInfo, VodDownloader, Task<int>> action)
{
    try
    {
        var settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddUserSecrets<Settings>(optional: true)
            .AddEnvironmentVariables("VAULTVOD_")
            .Build()
            .Get<Settings>() ?? new Settings();

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out var timeZone))
        {
            throw new VodException($"The time zone '{settings.TimeZone}' in the settings doesn't exist.");
        }

        var client = new TwitchDownloaderClient(new ProcessRunner(), settings.TwitchDownloaderPath, settings.FfmpegPath);
        return await action(settings, timeZone, new VodDownloader(client, timeZone, Console.WriteLine));
    }
    catch (OperationCanceledException)
    {
        Console.Error.WriteLine("Cancelled.");
        return 130;
    }
    catch (Exception e) when (e is VodException or IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}
