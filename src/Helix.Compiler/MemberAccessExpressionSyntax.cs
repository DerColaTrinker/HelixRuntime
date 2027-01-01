namespace Helix.Compiler;

/// <summary>Member-Zugriff: "objekt.Feld", "Typ.Methode", "this.x", "base.M".</summary>
public sealed class MemberAccessExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// Der Zugriff wurde über eine Erweiterungsmethode aufgelöst — der
    /// Empfänger wird beim Aufruf zum Argument 0 (statisches Lowering).
    /// </summary>
    public bool BoundViaExtension { get; set; }

    /// <summary>
    /// Null-conditional ("x?.Member"): der Zugriff liefert null, wenn der
    /// Empfänger null ist (der Emitter baut die Sprung-Weiche).
    /// </summary>
    public bool IsNullConditional { get; set; }

    /// <summary>
    /// Bei generischen extension-Klassen: die Klassen-Typparameter-Map
    /// (T -> int), mit der die Overload-Kandidaten zu substituieren sind.
    /// </summary>
    public Dictionary<string, TypeSymbol>? BoundExtensionMap { get; set; }

    public ExpressionSyntax Receiver { get; }
    public string MemberName { get; }

    public MemberAccessExpressionSyntax(ExpressionSyntax receiver, string memberName, SourceSpan span)
    {
        Receiver = receiver;
        MemberName = memberName;
        Span = span;
    }
}
