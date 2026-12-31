using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helix.Common;

/// <summary>
/// Liest und schreibt das Manifest als JSON (System.Text.Json ist Teil der
/// Standardbibliothek – bewusst keine externen NuGet-Pakete im Projekt).
/// </summary>
public static class ManifestJson
{
    // JSON-Optionen: Feldnamen in camelCase (üblich für Manifeste),
    // Enums werden als Namen geschrieben ("app" / "lib").
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>Serialisiert das Manifest in einen JSON-Text.</summary>
    public static string Write(ArchiveManifest manifest)
        => JsonSerializer.Serialize(manifest, Options);

    /// <summary>Parst einen JSON-Text zurück in ein Manifest.</summary>
    public static ArchiveManifest Parse(string json)
        => JsonSerializer.Deserialize<ArchiveManifest>(json, Options)
           ?? throw new InvalidDataException("manifest.json ist beschädigt (kein gültiges JSON).");
}
