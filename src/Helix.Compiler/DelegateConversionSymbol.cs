namespace Helix.Compiler;

/// <summary>
/// Vom Binder gesetzt: Der Ausdruck ist eine Methodengruppe, die zu einem
/// Delegaten konvertiert wurde ("Vergleich v = Werkzeuge.Max;"). Der Emitter
/// erzeugt daraus NewDelegate – bei Instanzmethoden wird der Empfänger mit
/// auf den Stapel gelegt, bei implizitem this ein LdArg 0 vorher emittiert.
/// </summary>
public sealed class DelegateConversionSymbol : Symbol
{
    /// <summary>Die Methode, auf die der Delegat zeigt.</summary>
    public MethodSymbol Method { get; }

    /// <summary>Der Ziel-Delegatentyp (bestimmt die Signatur).</summary>
    public TypeSymbol DelegateType { get; }

    /// <summary>true bei unqualifizierter Instanzmethode ("v = Methode;" -> this).</summary>
    public bool ImplicitThis { get; }

    public DelegateConversionSymbol(MethodSymbol method, TypeSymbol delegateType, bool implicitThis)
    {
        Method = method;
        DelegateType = delegateType;
        ImplicitThis = implicitThis;
        Name = method.Name;
    }

    public override string Name { get; set; }
    public override string KindName => "Delegatkonvertierung";
}
