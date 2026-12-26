using System.Net.Http;
using System.Text;

namespace ModernChat.Game;

/// <summary>The line to the server that knows who has ModernChat. Its code is in the server folder.</summary>
public sealed class LookupServer : IDisposable
{
    /// <summary>With an empty one nothing is ever sent.</summary>
    public const string Address = "https://mc.foxxyplugins.workers.dev/";

    private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 1024,
    };

    /// <summary>The answer, or null for any kind of failure.</summary>
    public async Task<string?> Post(string request)
    {
        try
        {
            using var response = await client.PostAsync(Address, new ByteArrayContent(Encoding.UTF8.GetBytes(request))).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsStringAsync().ConfigureAwait(false) : null;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or ObjectDisposedException)
        {
            return null;
        }
    }

    public void Dispose() => client.Dispose();
}
