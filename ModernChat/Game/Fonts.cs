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
            e.OnPreBuild(tk =>
            {
                var made = tk.Font = Make(tk, font, size, out var lower);
                // Only now: the game's letters are put in after the step for changes to the finished font.
                tk.RegisterPostBuild(() =>
                {
                    lower?.Invoke();
                    Glyphs.CenterTilde(made);
                });
            });
        });
        icons = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = size })));
    }

    /// <param name="lower">To run once the font is finished: puts what the font took from the game's usual font on the same line.</param>
    private static ImFontPtr Make(IFontAtlasBuildToolkitPreBuild tk, TextFont font, float size, out Action? lower)
    {
        lower = null;
        if (font == TextFont.Dalamud) return tk.AddDalamudDefaultFont(size);

        ImFontPtr made;
        var usual = new GameFontStyle(GameFontFamily.Axis, size);
        if (font == TextFont.Inter)
        {
            made = tk.AddFontFromMemory(InterFile.Value, new SafeFontConfig { SizePx = size, GlyphRanges = Inter.Nothing }, "Inter");
            tk.AddFontFromMemory(InterFile.Value, new SafeFontConfig { SizePx = size * Inter.LineToLetters, GlyphRanges = Inter.Letters, GlyphOffset = new(0, Inter.Down(size)), MergeFont = made }, "Inter");
            tk.AddGameGlyphs(usual, Inter.Others, made);
            lower = Lower(tk, made, usual, null);
        }
        else
        {
            // The usual one first: whatever the other has too is put over it.
            made = tk.AddGameGlyphs(usual, null, default);
            if (Family(font) is { } family)
            {
                var style = new GameFontStyle(family, size);
                tk.AddGameGlyphs(style, null, made);
                lower = Lower(tk, made, usual, style);
            }
        }

        tk.AttachExtraGlyphsForDalamudLanguage(new SafeFontConfig { SizePx = size, MergeFont = made });
        return made;
    }

    private static GameFontFamily? Family(TextFont font) => font switch
    {
        TextFont.Jupiter => GameFontFamily.Jupiter,
        TextFont.Miedinger => GameFontFamily.MiedingerMid,
        TextFont.TrumpGothic => GameFontFamily.TrumpGothic,
        _ => null,
    };

    private static readonly Lazy<byte[]> InterFile = new(() =>
    {
        using var file = typeof(Fonts).Assembly.GetManifestResourceStream("ModernChat.Inter.ttf")!;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    });

    private static Action? Lower(IFontAtlasBuildToolkitPreBuild tk, ImFontPtr font, GameFontStyle usual, GameFontStyle? other)
    {
        try
        {
            var scale = tk.Scale;
            var from = Table(usual.Scale(scale));
            var own = other is { } o ? Table(o.Scale(scale)).Glyphs.Select(g => g.CharInt).ToHashSet() : null;
            var borrowed = from.Glyphs.Select(g => g.CharInt).Where(c => c is > 0x20 and < 0xFFFF && (own == null ? Glyphs.Within(Inter.Others, c) : !own.Contains(c))).ToList();
            if (from.FindGlyph('H') is not { } h) return null;
            var line = (h.CurrentOffsetY + h.BoundingHeight) * usual.SizePt / from.FontHeader.Size;
            return () => Glyphs.Lower(font, borrowed, line, scale);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not line up the fonts");
            return null;
        }
    }

    /// <summary>The game's list of letters for a font, such as common/font/Jupiter_16.fdt.</summary>
    private static FdtReader Table(GameFontStyle style)
    {
        var name = style.FamilyAndSize.ToString();
        var letters = name.TrimEnd([.. "0123456789"]);
        return new FdtReader(Plugin.DataManager.GetFile($"common/font/{letters}_{name[letters.Length..]}.fdt")!.Data);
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
