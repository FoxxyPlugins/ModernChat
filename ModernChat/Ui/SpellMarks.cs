using System.Numerics;
using System.Text;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Underlines misspelled words in a text box, and offers better ones on a right click.</summary>
public sealed class SpellMarks(IChatHost host)
{
    private const uint Wrong = 0xE5534B;
    private readonly string popup = "##spelling";
    private (string Text, int Cursor, int Words, bool On, bool Ready) seen;
    private List<Misspelling> wrong = [];
    private List<(Vector2 Min, Vector2 Max, Misspelling What)> shown = [];
    private Misspelling chosen;
    private (Vector2 Min, Vector2 Max) place;
    private Task<List<string>>? offered;
    private uint box;
    private int length, cursor;
    private bool typing;

    /// <summary>Where a misspelled word is on screen.</summary>
    public Vector2? Find(string word) => shown.Where(s => s.What.Word == word).Select(s => (Vector2?)((s.Min + s.Max) / 2)).FirstOrDefault();

    /// <summary>Call from the box's own callback, which is where its scrolling part and the cursor are known.</summary>
    public void Follow(ref ImGuiInputTextCallbackData data)
    {
        box = ImGuiP.GetCurrentWindow().ID;
        if (data.BufTextLen != length) typing = true;
        else if (data.CursorPos != cursor) typing = false;
        (length, cursor) = (data.BufTextLen, data.CursorPos);
    }

    /// <param name="min">The box, and <paramref name="start"/> where its text starts when it is not scrolled.</param>
    /// <returns>The text with a word replaced, and the cursor behind that word in bytes. Null when nothing was picked.</returns>
    public (string Text, int Cursor)? Draw(ImDrawListPtr draw, string text, bool active, Vector2 min, Vector2 max, Vector2 start)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var typed = active && typing ? Encoding.UTF8.GetString(bytes, 0, Math.Clamp(cursor, 0, bytes.Length)).Length : -1;
        var now = (text, typed, host.Settings.Words.Count, host.Settings.SpellCheck, host.Speller.IsReady);
        if (now != seen) wrong = host.Commands.Runs(text) ? [] : host.Speller.Check(text, typed);
        seen = now;

        shown = [];
        if (wrong.Count > 0)
        {
            var size = ImGui.GetFontSize();
            var scroll = Vector2.Zero;
            if (box != 0 && ImGuiP.FindWindowByID(box) is { IsNull: false } window) scroll = window.Scroll;
            draw.PushClipRect(min, max, true);
            foreach (var word in wrong)
            {
                var line = word.Start == 0 ? 0 : text.LastIndexOf('\n', word.Start - 1) + 1;
                var row = text.AsSpan(0, line).Count('\n');
                var at = start - scroll + new Vector2(ImGui.CalcTextSize(text[line..word.Start]).X, row * size);
                var end = at + new Vector2(ImGui.CalcTextSize(word.Word).X, size);
                shown.Add((at, end, word));
                Wave(draw, at.X, end.X, end.Y);
            }

            draw.PopClipRect();
        }

        if (ImGui.IsMouseClicked(ImGuiMouseButton.Right) && ImGui.IsMouseHoveringRect(min, max) && ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem))
        {
            var mouse = ImGui.GetMousePos();
            foreach (var (from, to, what) in shown)
            {
                if (mouse.X < from.X || mouse.X > to.X || mouse.Y < from.Y || mouse.Y > to.Y) continue;
                (chosen, place) = (what, (from, to));
                offered = Task.Run(() => Speller.Suggest(what.Word));
                ImGui.OpenPopup(popup);
            }
        }

        return Menu(text);
    }

    private (string Text, int Cursor)? Menu(string text)
    {
        // It opens before the suggestions are there: room for all of them, the line and the dictionary.
        if (!Menus.BeginAt(popup, place.Min, place.Max, ImGui.GetTextLineHeightWithSpacing() * 7 + ImGui.GetStyle().WindowPadding.Y * 2)) return null;
        string? better = null;
        if (offered is not { IsCompletedSuccessfully: true }) ImGui.TextDisabled(offered is { IsFaulted: true } ? "No suggestions" : "Looking...");
        else if (offered.Result.Count == 0) ImGui.TextDisabled("No suggestions");
        else
            foreach (var word in offered.Result)
                if (ImGui.Selectable(word)) better = word;

        ImGui.Separator();
        if (ImGui.Selectable("Add to my dictionary"))
        {
            host.Speller.Add(chosen.Word);
            host.Save();
        }

        ImGui.EndPopup();
        // The text may have changed since, for example when it was sent.
        if (better == null || chosen.Start + chosen.Word.Length > text.Length || text.Substring(chosen.Start, chosen.Word.Length) != chosen.Word) return null;
        return (text.Remove(chosen.Start, chosen.Word.Length).Insert(chosen.Start, better), Encoding.UTF8.GetByteCount(text.AsSpan(0, chosen.Start)) + Encoding.UTF8.GetByteCount(better));
    }

    private static void Wave(ImDrawListPtr draw, float from, float to, float bottom)
    {
        var step = Theme.Px(2);
        var up = false;
        for (var x = from; x < to; x += step, up = !up)
            draw.AddLine(new Vector2(x, bottom - (up ? step : 0)), new Vector2(Math.Min(x + step, to), bottom - (up ? 0 : step)), Theme.Col(Wrong), Theme.Px(1));
    }
}
