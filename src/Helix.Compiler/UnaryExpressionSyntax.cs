namespace Helix.Compiler;

/// <summary>Unärer Ausdruck: "!bedingung" oder "-wert".</summary>
public sealed class UnaryExpressionSyntax : ExpressionSyntax
{
    public UnaryOperatorKind Op { get; }
    public ExpressionSyntax Operand { get; }

    public UnaryExpressionSyntax(UnaryOperatorKind op, ExpressionSyntax operand, SourceSpan span)
    {
        Op = op;
        Operand = operand;
        Span = span;
    }
}
