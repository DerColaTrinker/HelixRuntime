namespace Helix.Runtime;

/// <summary>
/// Ein Helix-Array (1-dimensional). Der Elementtyp ist als Typverweis
/// gespeichert (z. B. "int" oder "Demo.Person"), damit Typprüfungen
/// (CastClass/IsInst) möglich sind.
/// </summary>
public sealed class HelixArray : HelixObject
{
    /// <summary>Typverweis des Elementtyps.</summary>
    public string ElementTypeRef { get; }

    /// <summary>Die Elemente.</summary>
    public object?[] Data { get; }

    public int Length => Data.Length;

    public HelixArray(string elementTypeRef, object?[] data)
    {
        ElementTypeRef = elementTypeRef;
        Data = data;
    }
}
