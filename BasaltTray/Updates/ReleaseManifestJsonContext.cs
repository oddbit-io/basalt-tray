using System.Text.Json.Serialization;

namespace BasaltTray.Updates;

/// <summary>Compile-time JSON metadata of the release manifest.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ReleaseManifest))]
public partial class ReleaseManifestJsonContext : JsonSerializerContext;
