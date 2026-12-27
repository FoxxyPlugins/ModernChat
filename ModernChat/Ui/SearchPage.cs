using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Finds saved direct messages.</summary>
public sealed class SearchPage(IChatHost host, ChatView view)
{
    private string text = "";
    private string asked = "";
    private List<HistoryHit>? hits;
    private bool searching;

    public PlayerId? Only { get; set { field = value; hits = null; } }

    public void Draw()
    {
        ChatView.PageHeader(host, "Search direct messages", Icons.Back, "Back to chat", () => view.Toggle(Page.Search));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Theme.Px(6), Theme.Px(5)));
        ImGui.BeginChild("##search", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
        ImGui.PopStyleVar();
        // The button is as wide as its text, which depends on the font. In a very narrow window it goes below the box.
        var room = ImGui.GetContentRegionAvail().X - ButtonWidth("Search") - ImGui.GetStyle().ItemSpacing.X;
        var beside = room >= Theme.Px(60);
        ImGui.SetNextItemWidth(beside ? room : -1);
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        var go = ImGui.InputTextWithHint("##text", "Words to look for", ref text, 100, ImGuiInputTextFlags.EnterReturnsTrue);
        if (beside) ImGui.SameLine();
        if ((Theme.PrimaryButton("Search") || go) && text.Trim().Length > 0 && !searching)
        {
            searching = true;
            asked = text.Trim();
            host.SearchHistory(asked, Only, found => (hits, searching) = (found, false));
        }

        if (Only is { } only)
        {
            ImGui.PushTextWrapPos(0);
            ImGui.TextDisabled($"Only messages with {Names.Full(host.Settings, only)}.");
            ImGui.PopTextWrapPos();
            ImGui.SameLine();
            if (ImGui.GetContentRegionAvail().X < ButtonWidth("Search everyone")) ImGui.NewLine();
            if (ImGui.SmallButton(ImGui.GetContentRegionAvail().X < ButtonWidth("Search everyone") ? "Everyone" : "Search everyone")) Only = null;
        }

        if (searching) ImGui.TextDisabled("Searching...");
        else if (hits is { Count: 0 }) ImGui.TextDisabled($"No saved messages with \"{asked}\".");
        else if (hits != null)
            for (var i = 0; i < hits.Count; i++) Hit(hits[i], i);
        ImGui.EndChild();
    }

    private static float ButtonWidth(string label) => ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2;

    private void Hit(HistoryHit hit, int index)
    {
        var s = host.Settings;
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, Theme.Px(36));
        if (ImGui.InvisibleButton($"##hit{index}", size)) view.Show(hit.With);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, Theme.Col(ImGui.IsItemHovered() ? Theme.Raised : Theme.Surface), Theme.Px(4));
        if (ImGui.IsItemHovered()) Theme.Tip(Markdown.Split(hit.Line.Text));
        var name = Names.Full(s, hit.With);
        Theme.DrawText(draw, at + new Vector2(Theme.Px(6), 0), Theme.Px(15), Theme.Col(Names.Color(s, hit.With, Channel.Tell)), name);
        var when = hit.Line.Time.LocalDateTime.ToString(s.Clock24 ? "d MMM yyyy HH:mm" : "d MMM yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        Theme.DrawText(draw, at + new Vector2(size.X - Theme.TextWidth(when, Theme.Px(13)) - Theme.Px(6), Theme.Px(2)), Theme.Px(13), Theme.Col(Theme.Faint), when);
        Theme.DrawText(draw, at + new Vector2(Theme.Px(6), Theme.Px(17)), Theme.Px(15), Theme.Col(Theme.Text), Theme.Fit((hit.Line.Own ? "You: " : "") + Markdown.Plain(hit.Line), size.X - Theme.Px(12), Theme.Px(15)));
    }
}
