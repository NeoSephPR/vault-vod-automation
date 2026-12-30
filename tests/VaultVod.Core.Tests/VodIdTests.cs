using VaultVod.Core;

namespace VaultVod.Core.Tests;

public class VodIdTests
{
    [Theory]
    [InlineData("612942303")]
    [InlineData(" 612942303 ")]
    [InlineData("https://www.twitch.tv/videos/612942303")]
    [InlineData("twitch.tv/videos/612942303/")]
    [InlineData("https://m.twitch.tv/videos/612942303?t=1h2m3s")]
    [InlineData("https://www.twitch.tv/rafsgamevault/video/612942303")]
    [InlineData("https://www.twitch.tv/rafsgamevault/v/612942303?filter=archives")]
    public void Accepts_ids_and_links(string input) => Assert.Equal("612942303", VodId.Parse(input));

    [Theory]
    [InlineData("")]
    [InlineData("https://www.twitch.tv/rafsgamevault")]
    [InlineData("https://clips.twitch.tv/NurturingCalmHamburgerVoHiYo")]
    [InlineData("https://example.com/videos/612942303")]
    [InlineData("--help")]
    public void Rejects_anything_else(string input) => Assert.Throws<VodException>(() => VodId.Parse(input));
}
