using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What can be done with an item in a message.</summary>
public sealed class ItemMenu(IChatHost host)
{
    private Run? link;
    private ItemInfo? item;
    private bool open;

    public void Open(Run picked)
    {
        if (host.Item(picked) is not { } found) return;
        (link, item, open) = (picked, found, true);
    }

    public void Draw()
    {
        if (open) ImGui.OpenPopup("##item");
        open = false;
        if (!Menus.Begin("##item")) return;
        if (link != null && item != null)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Muted));
            ImGui.TextUnformatted(item.Name);
            ImGui.PopStyleColor();
            ImGui.Separator();
            foreach (var (action, label) in item.Actions())
                if (ImGui.Selectable(label)) host.UseItem(link, action);
        }

        ImGui.EndPopup();
    }
}
