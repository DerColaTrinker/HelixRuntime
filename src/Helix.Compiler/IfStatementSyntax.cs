namespace Helix.Compiler;

/// <summary>"if (bedingung) ... else ...".</summary>
public sealed class IfStatementSyntax : StatementSyntax
{
    /// <summary>
    /// Bei is-Muster-Bedingung ("x is Hund h"): das Symbol der Muster-Variable
    /// (der Emitter liest den Slot für den Cast-Store).
    /// </summary>
    public LocalSymbol? BoundPatternSymbol { get; set; }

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
