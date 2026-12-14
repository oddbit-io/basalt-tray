using System.Text.Json.Serialization;

namespace BasaltTray.Tray;

/// <summary>Body of <c>GET /health</c>.</summary>
public class HealthResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("service")]
    public string? Service { get; init; }

    [JsonPropertyName("model")]
    public string? Model { get; init; }

    [JsonPropertyName("loaded")]
    public bool Loaded { get; init; }

    [JsonPropertyName("loading")]
    public bool Loading { get; init; }

    [JsonPropertyName("percent")]
    public double? Percent { get; init; }
}
