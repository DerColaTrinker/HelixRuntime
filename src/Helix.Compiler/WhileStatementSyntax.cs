namespace Helix.Compiler;

/// <summary>"while (bedingung) ...".</summary>
public sealed class WhileStatementSyntax : StatementSyntax
{
    public ExpressionSyntax Condition { get; }
    public StatementSyntax Body { get; }

    public WhileStatementSyntax(ExpressionSyntax condition, StatementSyntax body, SourceSpan span)
    {
        Condition = condition;
        Body = body;
        Span = span;
    }
}
