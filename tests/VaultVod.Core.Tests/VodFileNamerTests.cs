using VaultVod.Core;

namespace VaultVod.Core.Tests;

public class VodFileNamerTests
{
    private static readonly TimeZoneInfo PuertoRico = TimeZoneInfo.FindSystemTimeZoneById("America/Puerto_Rico");

    private static string Name(string title, string createdAt = "2026-12-11T02:00:00Z") =>
        VodFileNamer.GetFileName(new VodInfo("1", title, DateTimeOffset.Parse(createdAt), TimeSpan.FromHours(2), false), PuertoRico);

    [Theory]
    [InlineData("The Vault Faces the Truth | P3R Pt 56", "2026-12-10 The Vault Faces the Truth - P3R Pt 56.mp4")]
    [InlineData("Memento Mori: The Vault's Final Night | Persona 3 Reload Finale", "2026-12-10 Memento Mori The Vault's Final Night - Persona 3 Reload Finale.mp4")]
    [InlineData("Fighting Games Galore: Silent Night, Deadly Fight | Strive, Tōkon, SamSho IV & SF6", "2026-12-10 Fighting Games Galore Silent Night, Deadly Fight - Strive, Tōkon, SamSho IV & SF6.mp4")]
    [InlineData("Episode 50! 🎉", "2026-12-10 Episode 50! 🎉.mp4")]
    [InlineData("a|b", "2026-12-10 a - b.mp4")]
    [InlineData("""Who? *What* "Where" <When> 1/2 C:\x""", "2026-12-10 Who What Where When 1 2 C x.mp4")]
    [InlineData("To be continued...", "2026-12-10 To be continued.mp4")]
    [InlineData("../../etc/passwd", "2026-12-10 etc passwd.mp4")]
    [InlineData("???", "2026-12-10 VOD 1.mp4")]
    public void Names_the_file_after_the_date_and_title(string title, string expected) => Assert.Equal(expected, Name(title));

    [Theory]
    [InlineData("2026-12-11T02:00:00Z", "2026-12-10")] // 10 PM on the 10th in Puerto Rico
    [InlineData("2026-12-11T03:59:59Z", "2026-12-10")]
    [InlineData("2026-12-11T04:00:00Z", "2026-12-11")]
    [InlineData("2026-12-27T18:00:00Z", "2026-12-27")] // a 2 PM weekend stream
    public void Uses_the_date_where_the_streamer_lives(string createdAt, string expectedDate) =>
        Assert.Equal($"{expectedDate} Title.mp4", Name("Title", createdAt));

    [Fact]
    public void Can_tell_apart_the_parts_of_a_split_stream()
    {
        var vod = new VodInfo("1", "Title", DateTimeOffset.Parse("2026-12-20T01:46:50Z"), TimeSpan.FromHours(2), false);
        Assert.Equal("2026-12-19 21-46 Title.mp4", VodFileNamer.GetFileName(vod, PuertoRico, withTime: true));
    }
}
