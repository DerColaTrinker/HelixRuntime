// Basisklasse aller JSON-Knoten: JsonNull, JsonBool, JsonNumber, JsonString,
// JsonArray und JsonObject. Den Baum liest man mit Musterproben
// ("if (wert is JsonObject obj) { ... }"), aufgebaut wird er vom JsonReader
// oder von Hand über die Add-Methoden bzw. Indexer.
namespace System.Json
{
    public class JsonValue
    {
    }
}
