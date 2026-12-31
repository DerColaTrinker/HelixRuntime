namespace Helix.Compiler;

/// <summary>
/// Ein eingebauter Member. In v1 bleibt nur der Array-Length-Sonderfall:
/// Arrays sind keine Klassen, daher kann "arr.Length" nicht über eine
/// Brückenklasse gebunden werden. Alle anderen Primitiv-Member laufen über
/// die Brückenklassen der BCL (System.String, System.Int32).
/// </summary>
public sealed class BuiltinMemberSymbol : Symbol
{
    public override string Name { get; set; }
    public override string KindName => "eingebautes Member";

    public BuiltinMemberKind Kind { get; }

    /// <summary>Name des Intrinsics in der Runtime (der Vollständigkeit halber).</summary>
    public string IntrinsicName { get; }

    /// <summary>Parametertypen (ohne Empfänger).</summary>
    public IReadOnlyList<TypeSymbol> ParameterTypes { get; }

    /// <summary>Rückgabetyp.</summary>
    public TypeSymbol ReturnType { get; }

    public BuiltinMemberSymbol(string name, BuiltinMemberKind kind, string intrinsicName,
        IReadOnlyList<TypeSymbol> parameterTypes, TypeSymbol returnType)
    {
        Name = name;
        Kind = kind;
        IntrinsicName = intrinsicName;
        ParameterTypes = parameterTypes;
        ReturnType = returnType;
    }
}
