using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>
/// The list of commands above the chat line while a command is being typed. The keyboard stays in the box: Tab takes the marked
/// one, and so does Enter once the arrow keys were used. Taking one only fills in the line.
/// </summary>
public sealed class CommandPopup(IChatHost host)
{
    private readonly PickList list = new("##ModernChatCommands");
    private string line = "", hushed = "";
    private double foundAt;

    /// <summary>The arrow keys were used, so Enter takes the marked one instead of sending.</summary>
    public bool Picking { get; private set; }
    public bool Open => list.Found != null && host.Settings.SuggestCommands;

    /// <summary>The line with the marked suggestion filled in.</summary>
    public string? Chosen => Open && list.Chosen is { } chosen ? list.Found!.Items[chosen].Text : null;

    public bool Pressed => Open && list.Pressed;

    public void Close()
    {
        (line, Picking) = ("", false);
        list.Show(null, true);
    }

    /// <summary>Stays closed for this line until it is changed, because the arrow keys are going through older ones.</summary>
    public void Hush(string text)
    {
        Close();
        hushed = text;
    }

    /// <param name="text">The line, without the breaks that only make it fit.</param>
    /// <param name="atEnd">The cursor is behind it.</param>
    public void Update(string text, bool atEnd)
    {
        if (text != hushed) hushed = "";
        if (!host.Settings.SuggestCommands || !atEnd || hushed.Length > 0 || !text.StartsWith('/') || text.Contains('\n'))
        {
            Close();
            return;
        }

        // Names can arrive late, so it looks again now and then.
        if (text == line && ImGui.GetTime() - foundAt < 1) return;
        if (text != line) Picking = false;
        list.Show(host.Commands.Find(text), text != line);
        (line, foundAt) = (text, ImGui.GetTime());
    }

    /// <summary>Up and down move the mark. False when they are free for something else.</summary>
    public bool Keys()
    {
        if (!Open || !list.Keys()) return false;
        Picking = true;
        return true;
    }

    /// <param name="min">The box it belongs to.</param>
    /// <returns>The line with what was clicked filled in.</returns>
    public string? Draw(Vector2 min, Vector2 max)
    {
        if (!Open) return null;
        var found = list.Found!;
        return list.Draw(min, max) is { } picked ? found.Items[picked].Text : null;
    }
}
