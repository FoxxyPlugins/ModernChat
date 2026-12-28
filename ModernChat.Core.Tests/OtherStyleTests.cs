namespace ModernChat.Core.Tests;

public class OtherStyleTests
{
    /// <summary>The colors of "Dalamud Standard", which has grey controls and dark red highlights.</summary>
    private static readonly OtherStyle Standard = new(new(0x0F0F0F, 0.93f), new(0xFFFFFF), new(0x808080), new(0x4A4A4A, 0.54f), new(0x8A8A8A, 0.4f),
        new(0x6E6E80, 0.5f), new(0x6E6E80, 0.5f), [new(0xDBDBDB), new(0xABABAB), new(0x7B1A1A, 0.95f)]);

    [Fact]
    public void ItsRedIsTheAccentAndCanBeRead()
    {
        var shades = Standard.Shades();
        Assert.Equal((0x0F0F0Fu, 0xFFFFFFu), (shades.Back, shades.Text));
        Assert.True(Contrast.Between(shades.Accent, shades.Back) >= Contrast.Readable);
        // Still a clear red.
        Assert.True((shades.Accent >> 16 & 255) > 2 * (shades.Accent >> 8 & 255));
    }

    [Fact]
    public void AStyleWithoutColorsHasAGreyAccent() =>
        Assert.Equal(0xDBDBDBu, (Standard with { Accents = [new(0xDBDBDB), new(0xABABAB)] }).Shades().Accent);

    [Theory]
    [InlineData(0x000000u)]
    [InlineData(0xFFFFFFu)]
    [InlineData(0x808080u)]
    [InlineData(0xF1E7D0u)]
    [InlineData(0x2B161Bu)]
    public void EverythingCanBeReadOnAnyBackground(uint back)
    {
        foreach (var other in (uint[])[0x000000, 0xFFFFFF, 0x7B1A1A, 0x3355FF, back])
        {
            var tone = new Tone(other);
            var shades = new OtherStyle(new(back), tone, tone, tone, tone, tone, tone, [tone]).Shades();
            Assert.All((uint[])[shades.Text, shades.Muted, shades.Accent], c => Assert.True(Contrast.Between(c, back) >= Contrast.Readable));
            Assert.NotEqual(shades.Surface, shades.Raised);
        }
    }

    [Fact]
    public void NamesFitItsBackgroundAndTheOwnColorsComeBack()
    {
        var s = new ChatSettings { Background = 0x2B161B, MatchDalamud = true };
        s.SetDalamudBack(0xFFFFFF);
        Assert.True(s.IsLight);
        Assert.Equal(0xFFFFFFu, s.Back);
        Assert.All(Channels.All, c => Assert.True(Contrast.Between(Names.Tint(s, c.Channel), 0xFFFFFF) >= Contrast.Readable));
        s.MatchDalamud = false;
        Assert.Equal(0x2B161Bu, s.Back);
    }

    [Fact]
    public void IsOffAtFirstAndSaved()
    {
        Assert.False(new ChatSettings().MatchDalamud);
        var saved = System.Text.Json.JsonSerializer.Serialize(new ChatSettings { MatchDalamud = true });
        Assert.True(System.Text.Json.JsonSerializer.Deserialize<ChatSettings>(saved)!.MatchDalamud);
    }
}
