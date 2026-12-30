using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Where a picture is on a texture.</summary>
/// <param name="Shape">Its width divided by its height.</param>
public readonly record struct EmojiPicture(ImTextureID Texture, Vector2 From, Vector2 To, float Shape);

/// <summary>What the screens need from the game. The preview tool has its own, so the real screens can be drawn without the game.</summary>
public interface IChatHost
{
    ChatSettings Settings { get; }
    ChatBook Book { get; }

    /// <summary>The character logged in, if any.</summary>
    PlayerId? Me { get; }

    /// <summary>The emoji pictures, once loaded.</summary>
    ImTextureID? EmojiSheet { get; }
    /// <summary>The picture of an emoji that is not on the sheet. Null while it is loading, or when it can't be had.</summary>
    EmojiPicture? Picture(EmojiInfo emoji);
    void UseBetterTtv(bool on);
    /// <summary>ModernChat's logo, once loaded.</summary>
    ImTextureID? Logo { get; }

    /// <summary>The friend list. Call its Want while it is on screen, to have it refreshed.</summary>
    FriendList Friends { get; }

    Speller Speller { get; }

    /// <summary>The commands of other plugins, to pick from while typing.</summary>
    CommandHelp Commands { get; }

    /// <summary>The game's auto-translate phrases.</summary>
    PhraseBook Phrases { get; }

    /// <summary>What a linkshell is called. Empty when there is none in that place, or when it isn't known.</summary>
    string ShellName(Channel channel);

    /// <summary>The chosen font could not be used, so the text is in Inter.</summary>
    bool FontFailed { get; }

    /// <summary>LinkPearl, the chat app in the Aetherphone plugin.</summary>
    LinkPearlState LinkPearl { get; }
    void TurnOffLinkPearl(bool off);
    void OpenLinkPearl();

    IDisposable IconFont();

    /// <summary>Sends text with a channel command in front. Long text goes out in several lines.</summary>
    void Send(string prefix, string text);
    /// <summary>Takes back an own direct message that waits for someone who is offline.</summary>
    void TakeBack(WaitingTell tell);
    /// <summary>Writes in a group chat, through the server.</summary>
    void SendAll(TabSettings group, string text);
    /// <summary>Someone's conversation is on screen: find out whether they have ModernChat.</summary>
    void LookUp(PlayerId player);
    /// <summary>Reads again who is in the party.</summary>
    void ReadParty();
    void OpenLink(Run link);

    /// <summary>What the tooltip says about a link of the game.</summary>
    string Describe(Run link);

    /// <summary>What the popup of an item shows. Null when the game doesn't know the item.</summary>
    ItemCard? Card(Run link);
    /// <summary>One of the game's icons, or null while it isn't there yet.</summary>
    ImTextureID? GameIcon(uint icon);
    /// <summary>The item behind a link. Null when the game doesn't know it.</summary>
    ItemInfo? Item(Run link);
    void UseItem(Run link, ItemAction action);
    /// <summary>What the item is called that goes out in place of <see cref="ItemLink.Code"/>.</summary>
    string? LinkedItem { get; }
    void Invite(PlayerId player);
    /// <summary>Why something can't be done with a player now, or null when it can.</summary>
    string? Blocked(PlayerAction action, PlayerId player);
    void Do(PlayerAction action, PlayerId player);

    /// <summary>The players around this one who can be targeted.</summary>
    IEnumerable<PlayerId> Nearby { get; }
    /// <summary>Targets someone in the game. Nothing happens when they aren't nearby.</summary>
    void Target(PlayerId player);
    void PlaySound(int sound);
    void Save();
    void PopOut(Conversation conversation);
    /// <summary>Opens the messages with someone to write to them, wherever they belong.</summary>
    void ShowPerson(PlayerId player);
    void Close();

    /// <summary>Opens or closes the larger window for the direct messages with someone.</summary>
    void SetRpMode(PlayerId player, bool on);
    void SetRpMode(TabSettings group, bool on);
    /// <summary>Makes a group chat tab and opens it.</summary>
    /// <param name="people">Everyone who is asked to join. They have ModernChat.</param>
    /// <param name="rp">In the larger window. Otherwise in the main one.</param>
    void StartGroup(IReadOnlyList<PlayerId> people, bool rp);
    /// <summary>Asks someone into a group chat, if they have ModernChat, or takes them out.</summary>
    void ChangeGroup(TabSettings group, PlayerId player, bool add);
    /// <summary>Invites everyone in a group chat who has ModernChat, and those who didn't join yet again.</summary>
    void ShareGroup(TabSettings group);
    /// <summary>Tells the others in a shared group chat that this person is gone. The tab is closed, and what was said stays in it.</summary>
    void LeaveGroup(TabSettings group);
    /// <summary>The same for its owner, with someone else as the next one.</summary>
    void LeaveGroup(TabSettings group, PlayerId next);
    /// <summary>Takes the tab out. A shared group chat of this person's is over for everyone then.</summary>
    void DeleteGroup(TabSettings group);
    /// <summary>Whether a shared group chat is connected to the server.</summary>
    bool GroupOnline(TabSettings group);
    /// <summary>Whether someone in a group chat is online with ModernChat.</summary>
    bool GroupOnline(TabSettings group, PlayerId player);
    /// <summary>Whether someone has ModernChat but can't be invited, because their version is older or they don't want to be found.</summary>
    bool MissesInvites(PlayerId player);
    /// <summary>Someone who can only be invited once both are online, because it was never checked that they are who they say.</summary>
    bool WaitsToMeet(PlayerId player);
    /// <summary>A group chat has a new name, which is saved and told to those who share it.</summary>
    void GroupRenamed(TabSettings group);
    void ShowMain();

    /// <summary>Opens the settings, on one tab's when given.</summary>
    void ShowSettings(TabSettings? tab = null);
    /// <summary>Looks through everything saved and on screen, newest first. The answer comes later, on the thread the screens are drawn on.</summary>
    void Search(ChatSearch search, Action<List<ChatLine>> done);
    void DeleteHistory(PlayerId player);
    void DeleteChannels();
    void OpenHistoryFolder();
    /// <summary>The folder with the saved messages.</summary>
    string HistoryFolder { get; }
    /// <summary>What there is to say about it, such as how moving it went.</summary>
    string HistoryNote { get; }
    bool HistoryMoving { get; }
    /// <summary>Asks for another folder, and moves everything there.</summary>
    void PickHistoryFolder();
    /// <summary>Moves everything back to the plugin's own folder.</summary>
    void ResetHistoryFolder();
}
