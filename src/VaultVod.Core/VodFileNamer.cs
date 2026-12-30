using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VaultVod.Core;

/// <summary>Builds names like <c>2026-12-10 The Vault Faces the Truth - P3R Pt 56.mp4</c>.</summary>
public static partial class VodFileNamer
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace { get; }

    /// <param name="timeZone">
    /// The streamer's time zone. Twitch reports UTC, where a 10 PM stream in Puerto Rico already falls on the next day.
    /// </param>
    public static string GetFileName(VodInfo vod, TimeZoneInfo timeZone)
    {
        var date = TimeZoneInfo.ConvertTime(vod.CreatedAt, timeZone).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var title = Sanitize(vod.Title);

        return title.Length == 0 ? $"{date} VOD {vod.Id}.mp4" : $"{date} {title}.mp4";
    }

    // The character list is fixed instead of Path.GetInvalidFileNameChars(), which on Linux allows
    // almost everything. The same stream must get the same name on every OS.
    private static string Sanitize(string title)
    {
        var name = new StringBuilder(title.Length);
        foreach (var c in title)
        {
            switch (c)
            {
                case '|':
                    name.Append(" - ");
                    break;
                case ':' or '/' or '\\':
                    name.Append(' ');
                    break;
                case '?' or '*' or '"' or '<' or '>':
                    break;
                default:
                    name.Append(char.IsControl(c) ? ' ' : c);
                    break;
            }
        }

        // Windows drops trailing dots and spaces, so they never belong in a name.
        return Whitespace.Replace(name.ToString(), " ").Trim(' ', '.', '-');
    }
}
