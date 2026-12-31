namespace Helix.Compiler;

/// <summary>Eine Ausdrucksanweisung: "MachWas();", "i++;" oder "x = 5;".</summary>
public sealed class ExpressionStatementSyntax : StatementSyntax
{
    public ExpressionSyntax Expression { get; }

    public ExpressionStatementSyntax(ExpressionSyntax expression, SourceSpan span)
    {
        Expression = expression;
        Span = span;
    }
}
