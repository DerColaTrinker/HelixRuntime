namespace Helix.Compiler;

/// <summary>
/// Postfix-Inkrement/Dekrement: "i++", "this.zahl--".
/// v1: nur als eigenständige Ausdrucksanweisung zulässig.
/// </summary>
public sealed class PostfixExpressionSyntax : ExpressionSyntax
{
    public PostfixOperatorKind Op { get; }
    public ExpressionSyntax Operand { get; }

    public PostfixExpressionSyntax(PostfixOperatorKind op, ExpressionSyntax operand, SourceSpan span)
    {
        Op = op;
        Operand = operand;
        Span = span;
    }
}
