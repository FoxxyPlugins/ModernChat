using Dalamud.Game.Chat;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Lumina.Text.Expressions;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Turns the game's chat lines into ModernChat's.</summary>
public static class ChatReader
{
    public static ChatLine Read(IChatMessage message, PlayerId me)
    {
        var channel = Channels.FromGame((int)message.LogKind);
        var outgoing = message.LogKind == XivChatType.TellOutgoing;
        var linked = message.Sender.Payloads.OfType<PlayerPayload>().FirstOrDefault();
        var written = Clean(message.Sender.TextValue);

        PlayerId? sender = linked != null ? new PlayerId(linked.PlayerName, linked.World.ValueNullable?.Name.ExtractText() ?? me.World)
            : written.Length > 0 && (written == me.Name || written.EndsWith(me.Name, StringComparison.Ordinal)) ? me
            : null;

        // A tell names the other person, also when it is your own.
        PlayerId? with = null;
        if (channel == Channel.Tell && sender is { } other)
        {
            with = other;
            if (outgoing) sender = me;
        }

        var runs = Runs(message.Message);
        var marked = channel.IsConversation() ? Mark.Take(runs) : null;
        // Only ModernChat writes those.
        if (channel == Channel.Tell && GroupLink.Read(string.Concat(runs.Select(r => r.Text))) != null) marked = true;
        return new ChatLine
        {
            Channel = channel,
            Player = sender,
            With = with,
            Speaker = sender == null ? written : "",
            Action = message.LogKind == XivChatType.CustomEmote,
            Own = outgoing || sender == me || sender == null && channel.IsOwnWithoutLink(message.LogKind == XivChatType.CustomEmote, written),
            Runs = runs,
            Marked = marked,
            Battle = BattleKind.FromGame((int)message.LogKind, (int)message.SourceKind, (int)message.TargetKind),
        };
    }

    private static List<Run> Runs(SeString text)
    {
        var runs = new List<Run>();
        var plain = new System.Text.StringBuilder();
        var link = LinkKind.None;
        string? data = null;
        var colors = new Stack<uint?>();

        // Colors can be inside each other; the last one that began counts.
        uint? Color() => colors.TryPeek(out var color) ? color : null;
        void Change(bool begins, uint? color)
        {
            Flush();
            if (begins) colors.Push(color);
            else colors.TryPop(out _);
        }

        void Flush()
        {
            if (plain.Length > 0)
            {
                if (link == LinkKind.None) runs.AddRange(Links.Find(plain.ToString(), Color()));
                else runs.Add(new Run(plain.ToString(), link, data, Color()));
            }

            plain.Clear();
        }

        foreach (var payload in text.Payloads)
            switch (payload)
            {
                case ItemPayload item:
                    Flush();
                    (link, data) = (LinkKind.Item, item.RawItemId.ToString());
                    break;
                case MapLinkPayload map:
                    Flush();
                    (link, data) = (LinkKind.Map, $"{map.TerritoryType.RowId},{map.Map.RowId},{map.RawX},{map.RawY}");
                    break;
                case QuestPayload quest:
                    Flush();
                    (link, data) = (LinkKind.Quest, quest.Quest.RowId.ToString());
                    break;
                case StatusPayload status:
                    Flush();
                    (link, data) = (LinkKind.Status, status.Status.RowId.ToString());
                    break;
                case PartyFinderPayload finder:
                    Flush();
                    (link, data) = finder.LinkType == PartyFinderPayload.PartyFinderLinkType.PartyFinderNotification ? (LinkKind.PartyFinder, "") : (LinkKind.Listing, finder.ListingId.ToString());
                    break;
                case RawPayload raw when ReadLink(raw) is { } other:
                    Flush();
                    (link, data) = (other.Kind, other.Id.ToString());
                    break;
                case RawPayload when payload.Equals(RawPayload.LinkTerminator):
                    Flush();
                    (link, data) = (LinkKind.None, null);
                    break;
                case UIForegroundPayload color:
                    Change(color.IsEnabled, color.UIColor.ValueNullable is { } known ? known.Dark >> 8 : Color());
                    break;
                case RawPayload raw when raw.Data is [_, (byte)MacroCode.Color, ..]:
                    var (begins, value) = ReadColor(raw);
                    Change(begins, value ?? Color());
                    break;
                case IconPayload icon when GameSigns.Letter((uint)icon.Icon) is { } sign:
                    plain.Append(sign);
                    break;
                case RawPayload raw when raw.Data is [_, (byte)MacroCode.Icon2, ..]:
                    if (ReadIcon(raw) is { } small) plain.Append(small);
                    break;
                case NewLinePayload:
                    plain.Append('\n');
                    break;
                case ITextProvider provider:
                    // The arrow the game draws in front of links says nothing in a window where links are colored.
                    plain.Append(link == LinkKind.None ? provider.Text : provider.Text.Replace(((char)SeIconChar.LinkMarker).ToString(), ""));
                    break;
            }

        Flush();
        return runs;
    }

    /// <summary>The links Dalamud has no type of its own for. Null when it is another one, or something else.</summary>
    private static (LinkKind Kind, uint Id)? ReadLink(RawPayload raw)
    {
        if (raw.Data is not [_, (byte)MacroCode.Link, ..]) return null;
        foreach (var payload in new ReadOnlySeStringSpan(raw.Data))
        {
            if (!payload.TryGetExpression(out var type, out var number) || !type.TryGetUInt(out var kind) || !number.TryGetUInt(out var id)) return null;
            return (LinkMacroPayloadType)kind switch
            {
                LinkMacroPayloadType.HowTo => (LinkKind.Help, id),
                LinkMacroPayloadType.Achievement => (LinkKind.Achievement, id),
                _ => null,
            };
        }

        return null;
    }

    /// <summary>The other way the game writes an icon.</summary>
    private static char? ReadIcon(RawPayload raw)
    {
        foreach (var payload in new ReadOnlySeStringSpan(raw.Data))
            return payload.TryGetExpression(out var number) && number.TryGetUInt(out var icon) ? GameSigns.Letter(icon) : null;
        return null;
    }

    /// <summary>A color given by its value and not by a number from the game's list. Null when it is something else.</summary>
    private static (bool Begins, uint? Color) ReadColor(RawPayload raw)
    {
        foreach (var payload in new ReadOnlySeStringSpan(raw.Data))
        {
            if (!payload.TryGetExpression(out var expression)) break;
            // Zero repeats the color around it.
            if (expression.TryGetUInt(out var value)) return (true, value == 0 ? null : value & 0xFFFFFF);
            if (expression.TryGetPlaceholderExpression(out var kind) && kind == (byte)ExpressionType.StackColor) return (false, null);
            break;
        }

        // One of the game's own that depends on settings: it begins something that ends later.
        return (true, null);
    }

    /// <summary>A name without the party number, friend mark and other symbols the game puts in front.</summary>
    private static string Clean(string name) =>
        string.Concat(name.Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.PrivateUse)).Trim();
}
