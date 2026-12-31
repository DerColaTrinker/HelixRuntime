namespace Helix.Compiler;

/// <summary>Explizite Typumwandlung: "(Typ)ausdruck".</summary>
public sealed class CastExpressionSyntax : ExpressionSyntax
{
    /// <summary>Geschriebener Zieltyp.</summary>
    public string TargetTypeName { get; }

    public ExpressionSyntax Expression { get; }

    /// <summary>Vom Binder aufgelöster Zieltyp (der Emitter liest diesen).</summary>
    public TypeSymbol? BoundTargetType { get; set; }

    public CastExpressionSyntax(string targetTypeName, ExpressionSyntax expression, SourceSpan span)
    {
        TargetTypeName = targetTypeName;
        Expression = expression;
        Span = span;
    }
}
