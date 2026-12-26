using Dalamud.Configuration;
using ModernChat.Core;

namespace ModernChat;

[Serializable]
public sealed class Configuration : ChatSettings, IPluginConfiguration
{
    public int Version { get; set; } = 1;
}
