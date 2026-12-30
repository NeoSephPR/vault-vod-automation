using System.Text.RegularExpressions;

namespace VaultVod.Core;

public static partial class VodId
{
    [GeneratedRegex(@"^(?:(?:https?://)?(?:(?:www|m)\.)?twitch\.tv/(?:videos|\w+/v(?:ideo)?)/)?(?<id>[0-9]+)/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern { get; }

    /// <summary>Accepts a bare VOD id or a twitch.tv VOD link, and returns the id.</summary>
    public static string Parse(string input)
    {
        var match = Pattern.Match(input.Trim());
        return match.Success
            ? match.Groups["id"].Value
            : throw new VodException($"'{input}' is not a Twitch VOD. Use a link like https://www.twitch.tv/videos/123456789, or only the number.");
    }
}
