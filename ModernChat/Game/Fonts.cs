using System.Collections.Concurrent;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ManagedFontAtlas;
using ModernChat.Core;
using ModernChat.Ui;

namespace ModernChat.Game;

/// <summary>The text and icon fonts at the chosen text size, drawn at that size so they stay sharp.</summary>
public sealed class Fonts(IUiBuilder ui) : IDisposable
{
    private IFontHandle? text, icons, oldText, oldIcons;
    private (int Points, TextFont Font) built;

    /// <summary>Makes the fonts again after the size or the font changed.</summary>
    /// <param name="points">As in a word processor: 12 points are 16 pixels, before Dalamud's own scale.</param>
    public void Use(int points, TextFont font)
    {
        if (built == (points, font)) return;
        built = (points, font);
        var size = MathF.Round(points * 4 / 3f);
        // Making them takes a moment. The old ones stay until then, or the text would jump to Dalamud's size and back.
        if (text is { Available: true })
        {
            DropOld();
            (oldText, oldIcons) = (text, icons);
        }
        else
        {
            text?.Dispose();
            icons?.Dispose();
        }

        text = ui.FontAtlas.NewDelegateFontHandle(e =>
        {
            GameLetters? letters = null;
            e.OnPreBuild(tk =>
            {
                var made = tk.Font = Make(tk, font, size, out letters, out var finish);
                // Only now: Dalamud puts the game's letters in after the step for changes to the finished font.
                tk.RegisterPostBuild(() =>
                {
                    finish?.Invoke();
                    Glyphs.CenterTilde(made);
                });
            });
            e.OnPostBuild(tk => letters?.Write(tk.NewImAtlas));
        });
        icons = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = size })));
    }

    /// <param name="letters">What is to be drawn once the font has its places for letters.</param>
    /// <param name="finish">To run once the font is finished: puts what it took from the game's usual font on the same line.</param>
    private static ImFontPtr Make(IFontAtlasBuildToolkitPreBuild tk, TextFont font, float size, out GameLetters? letters, out Action? finish)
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
                Plugin.Log.Warning(e, "Could not read the game's font, using the usual one");
                font = TextFont.Dalamud;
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

    private static readonly ConcurrentDictionary<TextFont, GameFont> Known = [];

    /// <summary>The largest size of each has the best pictures.</summary>
    private static GameFont Read(TextFont font) => Known.GetOrAdd(font, _ => new GameFont(
        File("common/font/" + font switch
        {
            TextFont.Jupiter => "Jupiter_46",
            TextFont.Miedinger => "MiedingerMid_36",
            TextFont.TrumpGothic => "TrumpGothic_68",
            _ => "AXIS_36",
        } + ".fdt"),
        i => File($"common/font/font{i + 1}.tex"),
        sign => Glyphs.Within(Inter.Letters, sign)));

    private static byte[] File(string path) => Plugin.DataManager.GetFile(path)?.Data ?? throw new FileNotFoundException(path);

    private static readonly Lazy<byte[]> InterFile = new(() =>
    {
        using var file = typeof(Fonts).Assembly.GetManifestResourceStream("ModernChat.Inter.ttf")!;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    });

    private static Action? Lower(IFontAtlasBuildToolkitPreBuild tk, ImFontPtr font, GameFontStyle usual, ushort[] taken)
    {
        try
        {
            var scale = tk.Scale;
            var name = usual.Scale(scale).FamilyAndSize.ToString();
            var letters = name.TrimEnd([.. "0123456789"]);
            var from = new FdtReader(File($"common/font/{letters}_{name[letters.Length..]}.fdt"));
            var signs = from.Glyphs.Select(g => g.CharInt).Where(c => Glyphs.Within(taken, c)).ToList();
            var line = from.FontHeader.Ascent * usual.SizePt / from.FontHeader.Size;
            return () => Glyphs.Lower(font, signs, line, scale);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not line up the fonts");
            return null;
        }
    }

    public IDisposable? PushText()
    {
        if (Ready) DropOld();
        return Ready ? text!.Push() : oldText is { Available: true } ? oldText.Push() : null;
    }

    public IDisposable PushIcons() => Ready ? icons!.Push() : oldIcons is { Available: true } ? oldIcons.Push() : ui.IconFontHandle.Push();

    private bool Ready => text is { Available: true } && icons is { Available: true };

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
