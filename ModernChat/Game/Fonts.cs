using System.Collections.Concurrent;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using ModernChat.Core;
using ModernChat.Ui;

namespace ModernChat.Game;

/// <summary>The text and icon fonts at the chosen text size, drawn at that size so they stay sharp.</summary>
/// <param name="file">Reads a file of the game.</param>
/// <param name="warn">Writes to the log.</param>
public sealed class Fonts(IUiBuilder ui, Func<string, byte[]> file, Action<Exception?, string> warn) : IDisposable
{
    /// <summary>What came of making the font.</summary>
    private sealed class Outcome
    {
        public volatile bool Unreadable;
    }

    private IFontHandle? text, icons, oldText, oldIcons;
    private Outcome outcome = new();
    private (float Size, TextFont Font) built;

    /// <summary>The chosen font could not be used, so the text is in Inter.</summary>
    public bool Failed { get; private set; }

    /// <summary>Call every frame. Makes the fonts again after the size or the font changed, or when the font turns out unreadable.</summary>
    /// <param name="points">As in a word processor: 12 points are 16 pixels, before Dalamud's own scale.</param>
    public void Use(int points, TextFont font) => Use(MathF.Round(points * 4 / 3f), font);

    public void Use(float size, TextFont font)
    {
        if (built != (size, font))
        {
            built = (size, font);
            Failed = false;
            Start(size, font);
        }
        else if (!Failed && font != TextFont.Inter && (outcome.Unreadable || text?.LoadException != null))
        {
            // Nobody could read the settings to choose another one.
            Failed = true;
            warn(text?.LoadException, $"The font {font} can't be read, using Inter");
            Start(size, TextFont.Inter);
        }
    }

    private void Start(float size, TextFont font)
    {
        // Making them takes a moment. The old ones stay until then, or the text would jump to Dalamud's size and back.
        if (Ready)
        {
            DropOld();
            (oldText, oldIcons) = (text, icons);
        }
        else
        {
            text?.Dispose();
            icons?.Dispose();
        }

        var result = outcome = new Outcome();
        // Dalamud calls this once before and once after the letters get their places. Whatever the second part needs from the
        // first has to go through RegisterPostBuild: a variable in here is a new one each time. That step is also the last one,
        // after Dalamud puts in its own letters.
        text = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk =>
        {
            var made = tk.Font = Make(tk, font, size, result, out var letters, out var finish);
            tk.RegisterPostBuild(() =>
            {
                letters?.Write(tk.NewImAtlas);
                finish?.Invoke();
                Glyphs.CenterTilde(made);
                if (letters != null && !Glyphs.Readable(made, tk.NewImAtlas)) result.Unreadable = true;
            });
        }));
        icons = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = size })));
    }

    /// <param name="letters">What is to be drawn once the font has its places for letters.</param>
    /// <param name="finish">To run once the font is finished: puts what it took from the game's usual font on the same line.</param>
    private ImFontPtr Make(IFontAtlasBuildToolkitPreBuild tk, TextFont font, float size, Outcome result, out GameLetters? letters, out Action? finish)
    {
        (letters, finish) = (null, null);
        GameFont? own = null, usual = null;
        if (font is not (TextFont.Inter or TextFont.Dalamud))
        {
            try
            {
                (own, usual) = (Read(font), Read(TextFont.Axis));
            }
            catch (Exception e)
            {
                warn(e, "Could not read the game's font");
                result.Unreadable = true;
            }
        }

        if (font == TextFont.Dalamud) return tk.AddDalamudDefaultFont(size);
        var made = tk.AddFontFromMemory(InterFile.Value, new SafeFontConfig { SizePx = size, GlyphRanges = Inter.Nothing }, "Inter");
        ushort[] others;
        if (own != null && usual != null)
        {
            letters = new GameLetters(tk.NewImAtlas, made, own, usual, size * tk.Scale, GameLetters.Caps(font));
            others = GameLetters.Others(letters.Signs);
        }
        else
        {
            tk.AddFontFromMemory(InterFile.Value, new SafeFontConfig { SizePx = size * Inter.LineToLetters, GlyphRanges = Inter.Letters, GlyphOffset = new(0, Inter.Down(size)), MergeFont = made }, "Inter");
            others = Inter.Others;
        }

        var style = new GameFontStyle(GameFontFamily.Axis, size);
        tk.AddGameGlyphs(style, others, made);
        finish = Lower(tk, made, style, others);
        tk.AttachExtraGlyphsForDalamudLanguage(new SafeFontConfig { SizePx = size, MergeFont = made });
        return made;
    }

    private readonly ConcurrentDictionary<TextFont, GameFont> Known = [];

    /// <summary>The largest size of each has the best pictures.</summary>
    private GameFont Read(TextFont font) => Known.GetOrAdd(font, _ => new GameFont(
        file("common/font/" + font switch
        {
            TextFont.Jupiter => "Jupiter_46",
            TextFont.Miedinger => "MiedingerMid_36",
            TextFont.TrumpGothic => "TrumpGothic_68",
            _ => "AXIS_36",
        } + ".fdt"),
        i => file($"common/font/font{i + 1}.tex"),
        sign => Glyphs.Within(Inter.Letters, sign)));

    private static readonly Lazy<byte[]> InterFile = new(() =>
    {
        using var inter = typeof(Fonts).Assembly.GetManifestResourceStream("ModernChat.Inter.ttf")!;
        var bytes = new byte[inter.Length];
        inter.ReadExactly(bytes);
        return bytes;
    });

    private Action? Lower(IFontAtlasBuildToolkitPreBuild tk, ImFontPtr font, GameFontStyle usual, ushort[] taken)
    {
        try
        {
            var scale = tk.Scale;
            var name = usual.Scale(scale).FamilyAndSize.ToString();
            var letters = name.TrimEnd([.. "0123456789"]);
            var from = new FdtReader(file($"common/font/{letters}_{name[letters.Length..]}.fdt"));
            var signs = from.Glyphs.Select(g => g.CharInt).Where(c => Glyphs.Within(taken, c)).ToList();
            var line = from.FontHeader.Ascent * usual.SizePt / from.FontHeader.Size;
            return () => Glyphs.Lower(font, signs, line, scale);
        }
        catch (Exception e)
        {
            warn(e, "Could not line up the fonts");
            return null;
        }
    }

    public IDisposable? PushText()
    {
        if (Ready) DropOld();
        return Ready ? text!.Push() : oldText is { Available: true } ? oldText.Push() : null;
    }

    public IDisposable PushIcons() => Ready ? icons!.Push() : oldIcons is { Available: true } ? oldIcons.Push() : ui.IconFontHandle.Push();

    private bool Ready => !outcome.Unreadable && text is { Available: true } && icons is { Available: true };

    private void DropOld()
    {
        oldText?.Dispose();
        oldIcons?.Dispose();
        (oldText, oldIcons) = (null, null);
    }

    public void Dispose()
    {
        DropOld();
        text?.Dispose();
        icons?.Dispose();
    }
}
