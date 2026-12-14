using System.Text.Json.Serialization;

namespace BasaltTray.Tray;

/// <summary>Compile-time JSON metadata for the bodies of the server's answers.</summary>
[JsonSerializable(typeof(HealthResponse))]
public partial class ServerJsonContext : JsonSerializerContext;
