namespace ModernChat.Core;

/// <summary>Where the chat keys go: the window last typed or clicked in, so that nothing lands in someone's DM by surprise.</summary>
public static class LastUsed
{
    /// <param name="main">When the main window was last used.</param>
    /// <param name="others">The other windows with a box to type in. One that is closed can't get the keyboard.</param>
    /// <returns>The window to type in, or null for the main one.</returns>
    public static T? Pick<T>(DateTime main, IEnumerable<(T Window, bool Open, DateTime Used)> others) where T : class =>
        others.Where(o => o.Open && o.Used > main).OrderByDescending(o => o.Used).Select(o => o.Window).FirstOrDefault();
}
