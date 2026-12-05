using System.Net.Http.Json;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>
/// The admin's game settings (setup choices and their defaults), fetched once per visit. When the server is slow or
/// offline the built-in defaults play, so the setup screen never waits long.
/// </summary>
public sealed class ConfigService(HttpClient http)
{
    private GameConfig? config;

    public async Task<GameConfig> GetAsync()
    {
        if (config is not null) return config;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            config = await http.GetFromJsonAsync("api/config", ContractsJsonContext.Default.GameConfig, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException or NotSupportedException)
        {
            // Offline, sleeping or older server: the defaults.
        }
        return config ??= new GameConfig();
    }
}
