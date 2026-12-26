namespace ModernChat.Core;

/// <summary>Whose a key press is.</summary>
public enum KeyTurn
{
    /// <summary>Nobody presses it.</summary>
    None,
    /// <summary>It does its work here, just now. The game must not see it.</summary>
    Act,
    /// <summary>It did its work here before and is still down. The game must not see it.</summary>
    Ours,
    /// <summary>The game's, or whatever has the keyboard there.</summary>
    Games,
}

/// <summary>
/// Follows one key. A press belongs to one side until the key is up again: an Enter that sends a message must not open the chat
/// line once more, and one that closes a prompt of the game must not go there next.
/// </summary>
public sealed class KeyPress
{
    private KeyTurn turn;

    /// <param name="down">The key is really down, whoever gets it.</param>
    /// <param name="seen">The game sees it as down.</param>
    /// <param name="typing">Someone types here, or in the window of another plugin.</param>
    /// <param name="games">What has the keyboard in the game wants this key, or it does nothing with these modifiers.</param>
    public KeyTurn Next(bool down, bool seen, bool typing, bool games)
    {
        if (!down && !seen) return turn = KeyTurn.None;
        if (turn == KeyTurn.Act) turn = KeyTurn.Ours;
        if (turn != KeyTurn.None) return turn;
        if (typing) return turn = KeyTurn.Ours;
        if (games) return turn = KeyTurn.Games;
        return seen ? turn = KeyTurn.Act : KeyTurn.None;
    }
}
