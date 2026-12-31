namespace Helix.Compiler;

/// <summary>"do anweisung while (bedingung);" – der Rumpf läuft mindestens einmal.</summary>
public sealed class DoWhileStatementSyntax : StatementSyntax
{
    public StatementSyntax Body { get; }
    public ExpressionSyntax Condition { get; }

    public DoWhileStatementSyntax(StatementSyntax body, ExpressionSyntax condition, SourceSpan span)
    {
        Body = body;
        Condition = condition;
        Span = span;
    }
}
