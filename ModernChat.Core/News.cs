namespace ModernChat.Core;

/// <summary>What the pop-up after an update says. For the next one, change the lines and count <see cref="Number"/> up.</summary>
public static class News
{
    /// <summary>Goes up only when there is something new to tell, not with every version.</summary>
    public const int Number = 2;

    public static readonly IReadOnlyList<string> Lines = ["Performance Improvements", "Cleaned up UI in some areas"];

    public const string Discord = "https://discord.gg/xQrtDr2V7z";
}
