namespace Helix.Compiler;

/// <summary>"if (bedingung) ... else ...".</summary>
public sealed class IfStatementSyntax : StatementSyntax
{
    public ExpressionSyntax Condition { get; }
    public StatementSyntax Then { get; }
    public StatementSyntax? Else { get; }

    public IfStatementSyntax(ExpressionSyntax condition, StatementSyntax then, StatementSyntax? elseStmt, SourceSpan span)
    {
        Condition = condition;
        Then = then;
        Else = elseStmt;
        Span = span;
    }
}
