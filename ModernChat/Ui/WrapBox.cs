using System.Text;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What a <see cref="SoftWrap"/> needs to work inside ImGui's text boxes.</summary>
public static class WrapBox
{
    public static (string Text, int Cursor) Fit(SoftWrap wrap, string text, int cursor, float width)
    {
        var font = ImGui.GetFont();
        var scale = ImGui.GetFontSize() / font.FontSize;
        return wrap.Fit(text, cursor, width, ImGui.GetFontSize(), c => font.GetCharAdvance(c) * scale);
    }

    /// <summary>Wraps what is in the box while it is being typed in.</summary>
    public static void Fit(SoftWrap wrap, ref ImGuiInputTextCallbackData data, float width)
    {
        // Undo steps back through the wraps too; doing them again right away would never let it get past one.
        if (ImGui.GetIO().KeyCtrl) return;
        var text = Encoding.UTF8.GetString(data.BufTextSpan);
        var cursor = Encoding.UTF8.GetString(data.BufTextSpan[..data.CursorPos]).Length;
        var (fitted, at) = Fit(wrap, text, cursor, width);
        if (fitted == text) return;
        data.DeleteChars(0, data.BufTextLen);
        data.InsertChars(0, fitted);
        data.CursorPos = data.SelectionStart = data.SelectionEnd = Outgoing.Bytes(fitted[..at]);
    }
}
