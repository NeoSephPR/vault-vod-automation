using System.Net;
using VaultVod.Core;

namespace VaultVod.Core.Tests;

public class HelixVodCatalogTests
{
    private readonly FakeHandler _handler = new();

    private Task<IReadOnlyList<VodSummary>> List() =>
        new HelixVodCatalog(new HttpClient(_handler), "my-id", "my-secret").GetPastBroadcastsAsync("vault", default);

    private static string Video(string id, string duration) =>
        $$"""{"id":"{{id}}","stream_id":"9","title":"T","created_at":"2026-12-20T01:46:50Z","viewable":"public","type":"archive","duration":"{{duration}}","muted_segments":null}""";

    [Fact]
    public async Task Reads_every_page()
    {
        _handler.Answer("""{"access_token":"tok","expires_in":5011271,"token_type":"bearer"}""");
        _handler.Answer("""{"data":[{"id":"77","login":"vault"}]}""");
        _handler.Answer($$$"""{"data":[{{{Video("1", "4h47m19s")}}},{{{Video("2", "46s")}}}],"pagination":{"cursor":"a=b"}}""");
        _handler.Answer($$$"""{"data":[{{{Video("3", "2h5s")}}}],"pagination":{}}""");

        var vods = await List();

        Assert.Equal(["1", "2", "3"], vods.Select(v => v.Id));
        Assert.Equal([new(4, 47, 19), new(0, 0, 46), new(2, 0, 5)], vods.Select(v => v.Length));
        Assert.Equal(
        [
            "POST https://id.twitch.tv/oauth2/token client_id=my-id&client_secret=my-secret&grant_type=client_credentials",
            "GET https://api.twitch.tv/helix/users?login=vault Bearer tok my-id",
            "GET https://api.twitch.tv/helix/videos?user_id=77&type=archive&first=100 Bearer tok my-id",
            "GET https://api.twitch.tv/helix/videos?user_id=77&type=archive&first=100&after=a%3Db Bearer tok my-id",
        ], _handler.Requests);
    }

    [Fact]
    public async Task Explains_wrong_credentials_without_repeating_them()
    {
        _handler.Answer("""{"status":403,"message":"invalid client secret"}""", HttpStatusCode.Forbidden);
        var error = await Assert.ThrowsAsync<VodException>(List);
        Assert.Contains("rejected", error.Message);
        Assert.DoesNotContain("my-secret", error.ToString());
    }

    [Fact]
    public async Task Explains_an_unknown_channel()
    {
        _handler.Answer("""{"access_token":"tok"}""");
        _handler.Answer("""{"data":[]}""");
        Assert.Contains("'vault'", (await Assert.ThrowsAsync<VodException>(List)).Message);
    }

    [Fact]
    public async Task Explains_a_Twitch_outage()
    {
        _handler.Answer("""{"access_token":"tok"}""");
        _handler.Answer("", HttpStatusCode.ServiceUnavailable);
        Assert.Contains("503", (await Assert.ThrowsAsync<VodException>(List)).Message);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _answers = new();

        public List<string> Requests { get; } = [];

        public void Answer(string json, HttpStatusCode status = HttpStatusCode.OK) =>
            _answers.Enqueue(new HttpResponseMessage(status) { Content = new StringContent(json) });

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var details = request.Content is null
                ? $"{request.Headers.Authorization} {string.Join(',', request.Headers.GetValues("Client-Id"))}"
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add($"{request.Method} {request.RequestUri!.AbsoluteUri} {details}");
            return _answers.Dequeue();
        }
    }
}
