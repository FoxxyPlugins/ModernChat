using System.Net.Http;
using System.Text;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The line to the server that knows who has ModernChat, passes on shared group chats, and keeps direct messages for people who are offline.</summary>
public sealed class LookupServer : IDisposable
{
    /// <summary>With an empty one nothing is ever sent.</summary>
    public const string Address = "https://mc.foxxyplugins.workers.dev/";

    private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 65536,
    };

    /// <summary>The answer, or null for any kind of failure.</summary>
    public Task<string?> Post(string request) => Post(request, null);

    /// <summary>The same, but tells it apart when the server doesn't know a group chat, or this person in it.</summary>
    public Task<string?> PostGroup(string request) => Post(request, GroupRelay.Refused);

    public static IRoomLine Enter(string room, string door) => new RoomLine(new Uri(Address.Replace("https:", "wss:")), room, door);

    private async Task<string?> Post(string request, string? refused)
    {
        try
        {
            using var response = await client.PostAsync(Address, new ByteArrayContent(Encoding.UTF8.GetBytes(request))).ConfigureAwait(false);
            if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return refused;
            if (!response.IsSuccessStatusCode) Plugin.Log.Information($"The server answered {(int)response.StatusCode}");
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or ObjectDisposedException)
        {
            Plugin.Log.Information($"The server can't be reached: {e.GetType().Name}");
            return null;
        }
    }

    public void Dispose() => client.Dispose();
}
