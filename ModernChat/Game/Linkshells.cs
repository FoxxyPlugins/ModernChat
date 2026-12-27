using FFXIVClientStructs.FFXIV.Client.UI.Info;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>What the linkshells someone is in are called.</summary>
public static unsafe class Linkshells
{
    /// <summary>Empty when there is none in that place.</summary>
    public static string Name(Channel channel)
    {
        try
        {
            if (channel is >= Channel.Linkshell1 and <= Channel.Linkshell8)
            {
                var proxy = InfoProxyLinkshell.Instance();
                if (proxy == null) return "";
                var entry = proxy->LinkShells[channel - Channel.Linkshell1];
                return entry.Id == 0 ? "" : proxy->GetLinkshellName(entry.Id).ToString().Trim();
            }

            if (channel is >= Channel.CrossLinkshell1 and <= Channel.CrossLinkshell8)
            {
                var proxy = InfoProxyCrossWorldLinkshell.Instance();
                return proxy == null ? "" : proxy->CrossWorldLinkshells[channel - Channel.CrossLinkshell1].Name.ToString().Trim();
            }
        }
        catch (Exception e)
        {
            // A game update can move these. The channels then have their numbers.
            Plugin.Log.Verbose(e, "Could not read the name of a linkshell");
        }

        return "";
    }
}
