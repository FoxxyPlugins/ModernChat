namespace ModernChat.Core;

/// <summary>What the pop-up after an update says. For the next one, change the lines and count <see cref="Number"/> up.</summary>
public static class News
{
    /// <summary>Goes up only when there is something new to tell, not with every version.</summary>
    public const int Number = 4;

    public const string Heading = "New:";
    public static readonly IReadOnlyList<string> Lines = ["/ cmd now shows all Plugin commands and recommendations."];

    /// <summary>Above the button to the Discord.</summary>
    public const string Help = "Have a suggestion or need support?";
    public const string Discord = "https://discord.gg/xQrtDr2V7z";
}
