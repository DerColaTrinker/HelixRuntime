namespace Helix.Compiler;

/// <summary>Binärer Ausdruck: "a + b", "x == y", "a && b", ...</summary>
public sealed class BinaryExpressionSyntax : ExpressionSyntax
{
    public BinaryOperatorKind Op { get; }
    public ExpressionSyntax Left { get; }
    public ExpressionSyntax Right { get; }

    public BinaryExpressionSyntax(BinaryOperatorKind op, ExpressionSyntax left, ExpressionSyntax right, SourceSpan span)
    {
        Op = op;
        Left = left;
        Right = right;
        Span = span;
    }
}
