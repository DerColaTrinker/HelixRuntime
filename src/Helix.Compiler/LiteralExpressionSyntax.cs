namespace Helix.Compiler;

/// <summary>Ein Literal: 42, "Text", true, false oder null.</summary>
public sealed class LiteralExpressionSyntax : ExpressionSyntax
{
    public LiteralKind Kind { get; }
    public int IntValue { get; }
    public string StringValue { get; }

    public LiteralExpressionSyntax(LiteralKind kind, int intValue, string stringValue, SourceSpan span)
    {
        Kind = kind;
        IntValue = intValue;
        StringValue = stringValue;
        Span = span;
    }
}
