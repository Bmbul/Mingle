using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using Mingle.Contracts;

namespace Mingle.Client.Services;

/// <summary>
/// The admin's game settings (setup choices and their defaults), fetched once per visit. When the server is slow or
/// offline the last ones this device got are used (else the built-in defaults), so the setup screen never waits long.
/// </summary>
public sealed class ConfigService(HttpClient http, IJSRuntime js)
{
    private const string Key = "mingle.config";
    private GameConfig? config;

    /// <summary>The settings known without asking the server; null on a device's first visit.</summary>
    public async Task<GameConfig?> SavedAsync()
    {
        if (config is not null) return config;
        try
        {
            return await js.InvokeAsync<string?>("mingle.get", Key) is { Length: > 0 } json
                ? JsonSerializer.Deserialize(json, ContractsJsonContext.Default.GameConfig) : null;
        }
        catch (Exception ex) when (ex is JsonException or JSException) { return null; }
    }

    private Task<GameConfig>? asking;

    /// <summary>The settings; a page's parts that ask at the same moment share one request.</summary>
    public Task<GameConfig> GetAsync() => config is not null ? Task.FromResult(config) : asking ??= AskAsync();

    private async Task<GameConfig> AskAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            config = await http.GetFromJsonAsync("api/config", ContractsJsonContext.Default.GameConfig, timeout.Token);
            await js.InvokeVoidAsync("mingle.set", Key, JsonSerializer.Serialize(config!, ContractsJsonContext.Default.GameConfig));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or JSException or TaskCanceledException or NotSupportedException)
        {
            // Offline, sleeping or older server, or the phone's storage is full.
        }
        return config ??= await SavedAsync() ?? new GameConfig();
    }
}
