namespace ModernChat.Core;

/// <summary>A message to a shared group chat that not everyone has yet.</summary>
public sealed class GroupMessage
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset At { get; set; }
}

/// <summary>A shared group chat that was left, which the server has to be told.</summary>
public sealed class LeftGroup
{
    public string As { get; set; } = "";
    public string Secret { get; set; } = "";
    public string Door { get; set; } = "";
    public DateTime At { get; set; }
}

/// <summary>How far an own message to a shared group chat got.</summary>
public sealed class Delivery
{
    /// <summary>The server has it, or passed it on already.</summary>
    public bool Sent { get; internal set; }
    /// <summary>Who doesn't have it yet.</summary>
    public HashSet<PlayerId> Missing { get; internal set; } = [];
    public bool Done => Sent && Missing.Count == 0;
}
