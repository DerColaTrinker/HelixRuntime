namespace Helix.Compiler;

/// <summary>
/// Zuweisung: "x = wert", "x += wert", ... Ziel (Target) muss eine lokalen
/// Variable, ein Feld, eine Property, ein statisches Feld oder ein
/// Array-Element sein.
/// </summary>
public sealed class AssignmentExpressionSyntax : ExpressionSyntax
{
    public AssignmentOperatorKind Op { get; }
    public ExpressionSyntax Target { get; }
    public ExpressionSyntax Value { get; }

    public AssignmentExpressionSyntax(AssignmentOperatorKind op, ExpressionSyntax target, ExpressionSyntax value, SourceSpan span)
    {
        Op = op;
        Target = target;
        Value = value;
        Span = span;
    }
}
