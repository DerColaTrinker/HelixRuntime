namespace Helix.Compiler;

/// <summary>Ein Lambda-Parameter: optionaler Typ + Name ("int x" oder "x").</summary>
public sealed class LambdaParameterSyntax
{
    /// <summary>Geschriebener Typ; null bei typinferierten Parametern ("x => ...").</summary>
    public string? TypeName { get; set; }

    public string Name { get; }

    public SourceSpan Span { get; set; }

    public LambdaParameterSyntax(string name, SourceSpan span)
    {
        Name = name;
        Span = span;
    }
}

/// <summary>
/// Ein Lambda-Ausdruck: "() => Ausdruck", "x => Ausdruck",
/// "(a, b) => Ausdruck" oder "(int a, int b) => { ... }".
///
/// Der Binder wandelt das Lambda in eine versteckte statische Methode
/// ("&lt;Lambda&gt;N") um und markiert den Knoten als Delegatkonvertierung —
/// der Emitter erzeugt daraus NewDelegate. Parametertypen kommen vom
/// Delegat-Zieltyp (Action/Func/...); erfassende Lambdas sind in v1 nicht
/// erlaubt (klare Fehlermeldung statt stiller Fehler).
/// </summary>
public sealed class LambdaExpressionSyntax : ExpressionSyntax
{
    public List<LambdaParameterSyntax> Parameters { get; } = new();

    /// <summary>Ausdruckskörper ("x => x * 2"); null bei Blockkörper.</summary>
    public ExpressionSyntax? ExpressionBody { get; set; }

    /// <summary>Blockkörper ("() => { ... }"); null bei Ausdruckskörper.</summary>
    public BlockSyntax? BlockBody { get; set; }

    /// <summary>Vom Binder gesetzt: das Lambda wurde als Delegat gebunden.</summary>
    public bool BoundAsDelegate { get; set; }

    /// <summary>
    /// Das Lambda ist als AUSDRUCKSBAUM gebunden (Zieltyp Expression&lt;T&gt;):
    /// Der Emitter erzeugt BCL-Knoten-Objekte statt Bytecode/Delegat.
    /// </summary>
    public bool BoundAsExpressionTree { get; set; }

    /// <summary>
    /// Bei Ausdrucksbaum-Bindung: der Ziel-Typ (Expression&lt;T&gt;), damit der
    /// Emitter die richtige Wurzel-Klasse instanziert.
    /// </summary>
    public TypeSymbol? BoundExpressionTreeTarget { get; set; }


    public LambdaExpressionSyntax(SourceSpan span)
    {
        Span = span;
    }
}
