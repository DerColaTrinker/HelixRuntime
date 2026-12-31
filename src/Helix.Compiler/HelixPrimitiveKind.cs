namespace Helix.Compiler;

/// <summary>
/// Die eingebauten Primitive von HCS. Sie werden in der VM direkt
/// dargestellt: int ist eine .NET-Ganzzahl, bool ein .NET-Boolean, string
/// ein .NET-String. Klassen dagegen sind Helix-Heap-Objekte.
/// </summary>
public enum HelixPrimitiveKind
{
    /// <summary>Kein Primitiv (Klasse oder Array).</summary>
    None,
    Int,
    Long,
    Float,
    Byte,
    Double,
    Char,
    Bool,
    String,
    Object,
    Void,
}
