using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VaultVod.Core;

/// <summary>Lists VODs with Twitch's official API, signed in as a registered application.</summary>
/// <remarks>
/// An application token is enough. A user sign-in would return the same list, because the API only covers published videos.
/// </remarks>
public sealed partial class HelixVodCatalog(HttpClient http, string clientId, string clientSecret) : IVodCatalog
{
    private const string TokenUrl = "https://id.twitch.tv/oauth2/token";
    private const string ApiUrl = "https://api.twitch.tv/helix";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [GeneratedRegex(@"^(?:(?<h>\d+)h)?(?:(?<m>\d+)m)?(?:(?<s>\d+)s)?$")]
    private static partial Regex Duration { get; }

    public async Task<IReadOnlyList<VodSummary>> GetPastBroadcastsAsync(string channel, CancellationToken cancellationToken)
    {
        try
        {
            var token = await GetTokenAsync(cancellationToken);

            var users = await GetAsync<User>($"users?login={Uri.EscapeDataString(channel)}", token, cancellationToken);
            var userId = users.Data.FirstOrDefault()?.Id ?? throw new VodException($"There is no Twitch channel named '{channel}'.");

            var vods = new List<VodSummary>();
            string? cursor = null;
            do
            {
                var after = cursor is null ? "" : $"&after={Uri.EscapeDataString(cursor)}";
                var page = await GetAsync<Video>($"videos?user_id={userId}&type=archive&first=100{after}", token, cancellationToken);
                vods.AddRange(page.Data.Select(v => new VodSummary(v.Id, v.Title, v.CreatedAt, ParseDuration(v.Duration))));
                cursor = page.Pagination?.Cursor;
            }
            while (!string.IsNullOrEmpty(cursor));

            return vods;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException)
        {
            throw new VodException($"Could not get the list of VODs from Twitch: {e.Message}", e);
        }
    }

    private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        using var body = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret,
            ["grant_type"] = "client_credentials",
        });
        using var response = await http.PostAsync(TokenUrl, body, cancellationToken);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new VodException("Twitch rejected the client ID or the client secret. Check both in your user secrets.");
        }

        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<Token>(JsonOptions, cancellationToken);
        return token?.AccessToken ?? throw new JsonException("The sign-in answer has no token.");
    }

    private async Task<Page<T>> GetAsync<T>(string pathAndQuery, string token, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{ApiUrl}/{pathAndQuery}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("Client-Id", clientId);

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Page<T>>(JsonOptions, cancellationToken)
            ?? throw new JsonException("The answer is empty.");
    }

    // Twitch writes 3h8m33s and leaves out the units that are zero.
    private static TimeSpan ParseDuration(string text)
    {
        var match = Duration.Match(text);
        return match.Success
            ? new TimeSpan(Unit("h"), Unit("m"), Unit("s"))
            : throw new JsonException($"Unknown duration '{text}'.");

        int Unit(string name) => match.Groups[name].Success ? int.Parse(match.Groups[name].Value, CultureInfo.InvariantCulture) : 0;
    }

    private sealed record Token(string AccessToken);

    private sealed record Page<T>(IReadOnlyList<T> Data, Pagination? Pagination);

    private sealed record Pagination(string? Cursor);

    private sealed record User(string Id);

    private sealed record Video(string Id, string Title, DateTimeOffset CreatedAt, string Duration);
}
