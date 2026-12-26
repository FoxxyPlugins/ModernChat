using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What the screens need from the game. The preview tool has its own, so the real screens can be drawn without the game.</summary>
public interface IChatHost
{
    ChatSettings Settings { get; }
    ChatBook Book { get; }

    /// <summary>The character logged in, if any.</summary>
    PlayerId? Me { get; }

    /// <summary>The emoji pictures, once loaded.</summary>
    ImTextureID? EmojiSheet { get; }

    /// <summary>The friend list. Call its Want while it is on screen, to have it refreshed.</summary>
    FriendList Friends { get; }

    Speller Speller { get; }

    /// <summary>Whether the last own direct message still had the hidden mark when the game showed it. Null before the first one.</summary>
    bool? MarkKept { get; }

    IDisposable IconFont();

    /// <summary>Sends text with a channel command in front. Long text goes out in several lines.</summary>
    void Send(string prefix, string text);
    /// <summary>Sends everyone in a group chat their own copy.</summary>
    void SendAll(TabSettings group, string text);
    /// <summary>Asks someone, with a line they can read, to turn on formatting.</summary>
    void Check(PlayerId player);
    void OpenLink(Run link);

    /// <summary>What the tooltip says about an item or map link.</summary>
    string Describe(Run link);
    void Invite(PlayerId player);
    void PlaySound(int sound);
    void Save();
    void PopOut(Conversation conversation);
    void Close();

    /// <summary>Opens or closes the larger window for the direct messages with someone.</summary>
    void SetRpMode(PlayerId player, bool on);
    void SetRpMode(TabSettings group, bool on);
    /// <summary>Makes a group chat tab and opens its larger window.</summary>
    void StartGroup(IReadOnlyList<PlayerId> people);
    /// <summary>Adds someone to a group chat, or takes them out.</summary>
    void ChangeGroup(TabSettings group, PlayerId player, bool add);
    void ShowMain();

    /// <summary>Opens the settings, on one tab's when given.</summary>
    void ShowSettings(TabSettings? tab = null);
    void SearchHistory(string text, PlayerId? only, Action<List<HistoryHit>> done);
    void DeleteHistory(PlayerId player);
    void DeleteChannels();
    void OpenHistoryFolder();
}
