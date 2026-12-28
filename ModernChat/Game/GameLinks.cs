using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The game's own windows for what is linked in a message, other than items and the map.</summary>
public static unsafe class GameLinks
{
    public static void Open(Run link)
    {
        if (link.Link == LinkKind.PartyFinder)
        {
            if (AgentLookingForGroup.Instance() is var finder && finder != null) finder->Show();
            return;
        }

        if (!uint.TryParse(link.Data, out var id)) return;
        try
        {
            switch (link.Link)
            {
                case LinkKind.Help when AgentHowTo.Instance() is var agent && agent != null:
                    agent->OpenHowTo(id);
                    break;
                case LinkKind.Quest when AgentQuestJournal.Instance() is var agent && agent != null:
                    // The game's own links have the number without the 65536 the sheet adds.
                    agent->OpenForQuest(id & 0xFFFF, 1);
                    break;
                case LinkKind.Achievement when AgentAchievement.Instance() is var agent && agent != null:
                    agent->OpenById(id);
                    break;
                case LinkKind.Listing when AgentLookingForGroup.Instance() is var agent && agent != null:
                    agent->OpenListing(id);
                    break;
            }
        }
        catch (Exception e)
        {
            // After a game patch a function may not be found until Dalamud is updated.
            Plugin.Log.Error(e, $"Couldn't open the {link.Link} link {id}");
        }
    }

    public static string Describe(Run link)
    {
        if (link.Link == LinkKind.PartyFinder) return "Click to open the Party Finder";
        if (!uint.TryParse(link.Data, out var id)) return "";
        switch (link.Link)
        {
            case LinkKind.Help: return "Click to open Active Help";
            case LinkKind.Quest: return "Click to open the journal";
            case LinkKind.Achievement: return "Click to open the achievement";
            case LinkKind.Listing: return "Click to open the Party Finder listing";
            // Nothing opens for these, the text is all there is.
            case LinkKind.Status when Plugin.DataManager.GetExcelSheet<Status>().GetRowOrDefault(id) is { } status:
                return $"{status.Name.ExtractText()}\n{status.Description.ExtractText()}".Trim();
            default: return "";
        }
    }
}
