namespace Helix.Compiler;

/// <summary>"return [ausdruck];".</summary>
public sealed class ReturnStatementSyntax : StatementSyntax
{
    public ExpressionSyntax? Expression { get; }

    public ReturnStatementSyntax(ExpressionSyntax? expression, SourceSpan span)
    {
        Expression = expression;
        Span = span;
    }
}
