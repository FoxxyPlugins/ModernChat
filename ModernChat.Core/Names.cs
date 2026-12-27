namespace ModernChat.Core;

/// <summary>How a player's name looks: its color and how much of it shows.</summary>
public static class Names
{
    /// <summary>0xRRGGBB for a player: their own chosen color, else a steady random one, else the channel's.</summary>
    public static uint Color(ChatSettings settings, PlayerId player, Channel channel) =>
        settings.Person(player)?.Color is { } own ? Fit(settings, own) : Automatic(settings, player, channel);

    /// <summary>A color made for the dark theme, changed as far as the chosen background needs.</summary>
    public static uint Fit(ChatSettings settings, uint color) =>
        settings.Background is { } back ? Contrast.Ensure(color, back) : settings.LightTheme ? Deepen(color) : color;

    /// <summary>What a channel's lines are written in. A color someone picked stays as it is, unless it can't be read on the background.</summary>
    public static uint Tint(ChatSettings settings, Channel channel) =>
        settings.ChannelColors.TryGetValue(channel, out var own) ? FitTo(own, settings.Back) : Fit(settings, settings.UsualColor(channel));

    private static readonly Dictionary<(uint, uint), uint> Fitted = [];

    /// <summary>A color that came with a line, changed only as far as it needs to be to be read on the background.</summary>
    public static uint FitTo(uint color, uint background)
    {
        if (Fitted.TryGetValue((color, background), out var found)) return found;
        if (Fitted.Count > 2000) Fitted.Clear();
        return Fitted[(color, background)] = Contrast.Ensure(color, background);
    }

    private static uint Automatic(ChatSettings settings, PlayerId player, Channel channel) =>
        settings.NameColors != NameColorMode.Random ? Tint(settings, channel)
        : settings.Background is { } back ? Contrast.Ensure(Random(player, settings.ColorSeed, settings.IsLight), back)
        : Random(player, settings.ColorSeed, settings.LightTheme);

    /// <summary>The color, dark enough to read on white.</summary>
    public static uint Deepen(uint color)
    {
        float r = color >> 16 & 255, g = color >> 8 & 255, b = color & 255;
        var light = (0.299f * r + 0.587f * g + 0.114f * b) / 255f;
        var by = MathF.Min(1, 0.4f / MathF.Max(light, 0.01f));
        return (uint)(r * by) << 16 | (uint)(g * by) << 8 | (uint)(b * by);
    }

    // Spaced by eye: evenly spaced numbers would give a third of all names a green that looks the same.
    private static readonly float[] Hues = [2, 16, 30, 44, 58, 82, 125, 158, 178, 194, 208, 224, 246, 266, 286, 306, 326, 344];

    /// <summary>The same player always gets the same color, until the seed changes.</summary>
    public static uint Random(PlayerId player, int seed, bool forLight = false)
    {
        // FNV-1a: string.GetHashCode differs every time the game starts.
        var hash = 2166136261u ^ (uint)seed * 16777619u;
        foreach (var c in player.Key) hash = (hash ^ char.ToLowerInvariant(c)) * 16777619u;
        hash ^= hash >> 15;
        hash *= 0x85EBCA6B;
        hash ^= hash >> 13;
        var hue = Hues[hash % Hues.Length];
        var saturation = 0.55f + (hash >> 10) % 30 / 100f;
        return FromHsl(hue, saturation, forLight ? 0.38f : 0.72f);
    }

    public static string Display(ChatSettings settings, PlayerId player)
    {
        if (settings.StreamerMode) return Initials(player);
        var nickname = settings.Person(player)?.Nickname;
        if (!string.IsNullOrWhiteSpace(nickname)) return nickname;
        var name = settings.NameStyle switch
        {
            NameStyle.First => player.FirstName,
            NameStyle.Initials => Initials(player),
            _ => player.Name,
        };
        return settings.ShowWorld && player.World.Length > 0 ? $"{name}@{player.World}" : name;
    }

    /// <summary>For settings and menus: the whole name, however names look in chat. Not in streamer mode, or when that is turned off.</summary>
    public static string Full(ChatSettings settings, PlayerId player)
    {
        if (settings.StreamerMode || !settings.FullNamesInMenus) return Display(settings, player);
        var name = settings.ShowWorld && player.World.Length > 0 ? $"{player.Name}@{player.World}" : player.Name;
        return settings.Person(player)?.Nickname is { } nickname && !string.IsNullOrWhiteSpace(nickname) ? $"{nickname} ({name})" : name;
    }

    public static string Initials(PlayerId player) => string.Join(' ', player.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(p => p[0] + "."));

    private static uint FromHsl(float hue, float s, float l)
    {
        uint Part(float n)
        {
            var k = (n + hue / 30f) % 12f;
            var v = l - s * MathF.Min(l, 1 - l) * MathF.Max(-1, MathF.Min(MathF.Min(k - 3, 9 - k), 1));
            return (uint)MathF.Round(v * 255);
        }

        return Part(0) << 16 | Part(8) << 8 | Part(4);
    }
}
