using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace BasaltTray.Tray;

/// <summary>HTTP calls to a running Basalt server.</summary>
public class ServerClient : IDisposable
{
    private static readonly TimeSpan HealthTimeout = TimeSpan.FromSeconds(3);

    private readonly HttpClient _http;

    // A model load answers after the weights are in place, which can take minutes.
    public ServerClient(Uri address)
    {
        Address = address;
        _http = new HttpClient { BaseAddress = address, Timeout = Timeout.InfiniteTimeSpan };
    }

    public Uri Address { get; }

    /// <summary>The health report, or null while the server gives no answer.</summary>
    public async Task<HealthResponse?> ReadHealthAsync()
    {
        using var timeout = new CancellationTokenSource(HealthTimeout);
        try
        {
            using var response = await _http.GetAsync("health", timeout.Token);
            var health = await response.Content.ReadFromJsonAsync(ServerJsonContext.Default.HealthResponse,
                timeout.Token);
            return health?.Service == "basalt" ? health : null;
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException)
        {
            // An absent server is an expected state that the tray shows.
            return null;
        }
    }

    public Task LoadAsync() => PostAsync("v1/load");

    public Task UnloadAsync() => PostAsync("v1/unload");

    public void Dispose()
    {
        _http.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task PostAsync(string path)
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(path, content);
        response.EnsureSuccessStatusCode();
    }
}
