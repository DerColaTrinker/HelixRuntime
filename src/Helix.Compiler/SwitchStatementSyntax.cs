namespace Helix.Compiler;

/// <summary>
/// Eine case-Markierung in einem switch: ein Konstantenausdruck
/// (Literal, const-Feld oder enum-Konstante) oder "default".
/// </summary>
public sealed class SwitchLabelSyntax : SyntaxNode
{
    /// <summary>Der Konstantenausdruck oder null bei "default:".</summary>
    public ExpressionSyntax? Value { get; }

    public bool IsDefault => Value == null;

    public SwitchLabelSyntax(ExpressionSyntax? value, SourceSpan span)
    {
        Value = value;
        Span = span;
    }
}

/// <summary>
/// Eine switch-Sektion: ein oder mehrere case-Labels plus die Anweisungen.
/// Anders als in C# gibt es KEIN automatisches Fallthrough – nach den
/// Anweisungen wird automatisch zum switch-Ende gesprungen (C# bräuchte break).
/// </summary>
public sealed class SwitchSectionSyntax : SyntaxNode
{
    public List<SwitchLabelSyntax> Labels { get; } = new();
    public List<StatementSyntax> Statements { get; } = new();
}

/// <summary>
/// "switch (ausdruck) { case 1: ... default: ... }" – für int, char, string
/// und enums. Der Emitter setzt das in eine if/else-Kette um.
/// </summary>
public sealed class SwitchStatementSyntax : StatementSyntax
{
    public ExpressionSyntax Condition { get; }
    public List<SwitchSectionSyntax> Sections { get; } = new();

    public SwitchStatementSyntax(ExpressionSyntax condition, SourceSpan span)
    {
        Condition = condition;
        Span = span;
    }
}
