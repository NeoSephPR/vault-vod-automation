using System.CommandLine;
using Microsoft.Extensions.Configuration;
using VaultVod.Cli;
using VaultVod.Core;

var vodArgument = new Argument<string>("vod") { Description = "The VOD's link or its number." };
var outputOption = new Option<string?>("--output", "-o") { Description = "The folder to save to." };
var qualityOption = new Option<string?>("--quality", "-q") { Description = "For example 1080p60. The default is the best available." };
var overwriteOption = new Option<bool>("--overwrite") { Description = "Replace the file if it already exists." };
var withTimeOption = new Option<bool>("--with-time") { Description = "Add the start time to the name, for a stream that was split into several VODs." };

var command = new RootCommand("Downloads a Twitch VOD and names it after the stream's date and title.")
{
    vodArgument, outputOption, qualityOption, overwriteOption, withTimeOption,
};

command.SetAction(async (parseResult, cancellationToken) =>
{
    try
    {
        var settings = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddEnvironmentVariables("VAULTVOD_")
            .Build()
            .Get<Settings>() ?? new Settings();

        if (!TimeZoneInfo.TryFindSystemTimeZoneById(settings.TimeZone, out var timeZone))
        {
            throw new VodException($"The time zone '{settings.TimeZone}' in the settings doesn't exist.");
        }

        var client = new TwitchDownloaderClient(new ProcessRunner(), settings.TwitchDownloaderPath, settings.FfmpegPath);
        var downloader = new VodDownloader(client, timeZone, Console.WriteLine);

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
});

return await command.Parse(args).InvokeAsync();
