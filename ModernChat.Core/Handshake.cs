namespace ModernChat.Core;

public enum HandshakeStep { None, Ask, Enabled }

/// <summary>
/// An open way for two people to turn on formatting with each other: one line that anyone can read, sent when someone
/// picks "Check for ModernChat", and one back when the other person agrees. Nothing is ever sent without a click.
/// </summary>
public static class Handshake
{
    public const string Ask = "Lets Enable MC!";
    public const string Enabled = "MC Enabled!";

    public static HandshakeStep Read(string text) => text.Trim() switch
    {
        var t when t.Equals(Ask, StringComparison.OrdinalIgnoreCase) => HandshakeStep.Ask,
        var t when t.Equals(Enabled, StringComparison.OrdinalIgnoreCase) => HandshakeStep.Enabled,
        _ => HandshakeStep.None,
    };
}
