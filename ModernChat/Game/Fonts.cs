using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using ModernChat.Ui;

namespace ModernChat.Game;

/// <summary>The text and icon fonts at the chosen text size, drawn at that size so they stay sharp.</summary>
public sealed class Fonts(IUiBuilder ui) : IDisposable
{
    private IFontHandle? text, icons, oldText, oldIcons;
    private int built;

    /// <summary>Makes the fonts again after the size changed.</summary>
    /// <param name="points">As in a word processor: 12 points are 16 pixels, before Dalamud's own scale.</param>
    public void Use(int points)
    {
        if (built == points) return;
        built = points;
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
            e.OnPreBuild(tk => tk.AddDalamudDefaultFont(size));
            e.OnPostBuild(tk => Glyphs.CenterTilde(tk.Font));
        });
        icons = ui.FontAtlas.NewDelegateFontHandle(e => e.OnPreBuild(tk => tk.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = size })));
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
