namespace Helix.Runtime;

/// <summary>Eine Instanz einer Helix-Klasse: Typ-Verweis plus Feld-Array.</summary>
public sealed class HelixInstance : HelixObject
{
    /// <summary>Die Laufzeitklasse der Instanz.</summary>
    public RuntimeType Type { get; }

    /// <summary>Die Instanzfelder (Index = FieldSlot; statische Felder liegen im Typ).</summary>
    public object?[] Fields { get; }

    public HelixInstance(RuntimeType type, object?[] fields)
    {
        Type = type;
        Fields = fields;
    }
}
