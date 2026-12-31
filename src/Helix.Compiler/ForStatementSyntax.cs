namespace Helix.Compiler;

/// <summary>
/// "for (init; bedingung; update) ...". Initialisierer ist eine lokale
/// Deklaration oder eine Ausdrucksanweisung, Update ein Ausdruck
/// (Zuweisung oder i++/i--).
/// </summary>
public sealed class ForStatementSyntax : StatementSyntax
{
    /// <summary>Initialisierer (Lokale Deklaration oder Ausdrucksanweisung) oder null.</summary>
    public StatementSyntax? Initializer { get; }

    /// <summary>Bedingung; null bedeutet "wahr" (Endlosschleife mit break).</summary>
    public ExpressionSyntax? Condition { get; }

    /// <summary>Update-Ausdruck (z. B. "i++") oder null.</summary>
    public ExpressionSyntax? Update { get; }

    public StatementSyntax Body { get; }

    public ForStatementSyntax(StatementSyntax? initializer, ExpressionSyntax? condition, ExpressionSyntax? update, StatementSyntax body, SourceSpan span)
    {
        Initializer = initializer;
        Condition = condition;
        Update = update;
        Body = body;
        Span = span;
    }
}
