namespace Helix.Compiler;

/// <summary>Typprobe: "ausdruck is Typ" -> bool.</summary>
public sealed class IsExpressionSyntax : ExpressionSyntax
{
    public ExpressionSyntax Expression { get; }
    public string TypeName { get; }

    /// <summary>Vom Binder aufgelöster Zieltyp (der Emitter liest diesen).</summary>
    public TypeSymbol? BoundTargetType { get; set; }

    public IsExpressionSyntax(ExpressionSyntax expression, string typeName, SourceSpan span)
    {
        Expression = expression;
        TypeName = typeName;
        Span = span;
    }
}
