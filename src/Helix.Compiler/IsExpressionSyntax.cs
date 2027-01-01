namespace Helix.Compiler;

/// <summary>
/// Typprobe: "ausdruck is Typ" -> bool. Mit Muster-Variable:
/// "ausdruck is Typ name" — die Variable wird im Then-Zweig deklariert
/// und enthält den gecasteten Wert.
/// </summary>
public sealed class IsExpressionSyntax : ExpressionSyntax
{
    public ExpressionSyntax Expression { get; }
    public string TypeName { get; }

    /// <summary>Der Muster-Variablen-Name ("x is Hund h" -> "h") oder null.</summary>
    public string? PatternName { get; }

    /// <summary>Vom Binder aufgelöster Zieltyp (der Emitter liest diesen).</summary>
    public TypeSymbol? BoundTargetType { get; set; }

    /// <summary>Vom Binder erzeugtes Symbol der Muster-Variable (der Emitter liest den Slot).</summary>
    public LocalSymbol? BoundPatternSymbol { get; set; }

    public IsExpressionSyntax(ExpressionSyntax expression, string typeName, string? patternName, SourceSpan span)
    {
        Expression = expression;
        TypeName = typeName;
        PatternName = patternName;
        Span = span;
    }
}
