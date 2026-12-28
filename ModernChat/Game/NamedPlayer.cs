using System.Runtime.InteropServices;
using System.Text;
using Dalamud.Hooking;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>
/// The game's /friendlist and /blacklist only take a placeholder such as &lt;t&gt;, not a name. This answers one of its own with
/// the name of someone who doesn't have to be nearby.
/// </summary>
public sealed unsafe class NamedPlayer : IDisposable
{
    public const string Placeholder = "<modernchat>";

    private delegate byte* Resolve(nint module, byte* placeholder, byte first, byte second);

    // The game's function that turns a placeholder in a command into a name.
    private const string Signature = "E8 ?? ?? ?? ?? 48 85 C0 0F 84 ?? ?? ?? ?? 48 8B D0 49 8D 4F";
    private const int Room = 128;

    private readonly Hook<Resolve>? hook;
    private readonly byte* answer = (byte*)Marshal.AllocHGlobal(Room);
    private byte[]? name;
    private DateTime until;

    public NamedPlayer()
    {
        try
        {
            hook = Plugin.Hooks.HookFromSignature<Resolve>(Signature, OnResolve);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Adding friends and blacklisting won't work");
        }
    }

    public bool Works => hook != null;

    /// <summary>Whom the next command with <see cref="Placeholder"/> is about. Call it right before that goes out.</summary>
    public void Next(PlayerId player)
    {
        (name, until) = (Encoding.UTF8.GetBytes(player.Key + "\0"), DateTime.UtcNow + TimeSpan.FromSeconds(2));
        hook?.Enable();
    }

    private byte* OnResolve(nint module, byte* placeholder, byte first, byte second)
    {
        if (name is not { Length: <= Room } said || DateTime.UtcNow > until || placeholder == null || Marshal.PtrToStringUTF8((nint)placeholder) != Placeholder)
            return hook!.Original(module, placeholder, first, second);
        name = null;
        said.CopyTo(new Span<byte>(answer, Room));
        return answer;
    }

    public void Dispose()
    {
        hook?.Dispose();
        Marshal.FreeHGlobal((nint)answer);
    }
}
