namespace Helix.Compiler;

/// <summary>"throw ausdruck;" – wirft eine Ausnahme (muss von Exception erben).</summary>
public sealed class ThrowStatementSyntax : StatementSyntax
{
    public ExpressionSyntax Expression { get; }

    public ThrowStatementSyntax(ExpressionSyntax expression, SourceSpan span)
    {
        Expression = expression;
        Span = span;
    }
}
