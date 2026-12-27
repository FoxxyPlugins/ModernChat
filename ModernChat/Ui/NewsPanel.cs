using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What is new, shown once after an update.</summary>
public static class NewsPanel
{
    /// <summary>True once it is closed.</summary>
    public static bool Draw(IChatHost host)
    {
        var pad = Theme.Px(14);
        ImGui.SetCursorPos(ImGui.GetCursorPos() + new Vector2(pad, Theme.Px(12)));
        ImGui.BeginGroup();
        ImGui.TextColored(Theme.Vec(Theme.Accent), "ModernChat");
        ImGui.Dummy(new Vector2(Theme.Px(240), Theme.Px(2)));
        ImGui.TextUnformatted("Updates:");
        foreach (var line in News.Lines)
        {
            ImGui.Bullet();
            ImGui.SameLine();
            ImGui.TextUnformatted(line);
        }

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.TextUnformatted("Join the Discord:");
        ImGui.TextColored(Theme.Vec(Theme.Accent), News.Discord.Replace("https://", ""));
        if (ImGui.IsItemHovered())
        {
            Theme.Hand();
            var (min, max) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
            ImGui.GetWindowDrawList().AddLine(new Vector2(min.X, max.Y), max, Theme.Col(Theme.Accent));
        }

        if (ImGui.IsItemClicked()) host.OpenLink(new Run(News.Discord, LinkKind.Url, News.Discord));
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        var closed = Theme.PrimaryButton("Close");
        ImGui.EndGroup();
        // Makes room on the right and at the bottom too.
        ImGui.SetCursorPos(ImGui.GetItemRectMax() - ImGui.GetWindowPos());
        ImGui.Dummy(new Vector2(pad, Theme.Px(12)));
        return closed;
    }
}
