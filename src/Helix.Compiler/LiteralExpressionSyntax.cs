namespace Helix.Compiler;

/// <summary>Ein Literal: 42, "Text", true, false oder null.</summary>
public sealed class LiteralExpressionSyntax : ExpressionSyntax
{
    public LiteralKind Kind { get; }
    public int IntValue { get; }
    public double DoubleValue { get; }
    public char CharValue { get; }
    public string StringValue { get; }

    public LiteralExpressionSyntax(LiteralKind kind, int intValue, double doubleValue, char charValue,
        string stringValue, SourceSpan span)
    {
        Kind = kind;
        IntValue = intValue;
        DoubleValue = doubleValue;
        CharValue = charValue;
        StringValue = stringValue;
        Span = span;
    }
}
