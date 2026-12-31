namespace Helix.Compiler;

/// <summary>
/// Ein Token: das kleinste Element, das der Lexer liefert.
/// Enthält Art, Text, ggf. Wert und die Quelltextposition.
/// </summary>
public sealed class HelixToken
{
    public HelixTokenKind Kind { get; }
    public string Text { get; }
    public int IntValue { get; }
    public double DoubleValue { get; }
    public string StringValue { get; }
    public List<(bool IsExpression, string Text)>? InterpolatedParts { get; }
    public SourceSpan Span { get; }

    public HelixToken(HelixTokenKind kind, string text, int intValue, string stringValue, SourceSpan span)
        : this(kind, text, intValue, 0, stringValue, span)
    {
    }

    public HelixToken(HelixTokenKind kind, string text, int intValue, double doubleValue, string stringValue, SourceSpan span)
        : this(kind, text, intValue, doubleValue, stringValue, null, span)
    {
    }

    public HelixToken(HelixTokenKind kind, string text, int intValue, double doubleValue,
        string stringValue, List<(bool IsExpression, string Text)>? interpolatedParts, SourceSpan span)
    {
        Kind = kind;
        Text = text;
        IntValue = intValue;
        DoubleValue = doubleValue;
        StringValue = stringValue;
        InterpolatedParts = interpolatedParts;
        Span = span;
    }

    /// <summary>Ist das Token eines der Typ-Schlüsselwörter (int, double, bool, ...)?</summary>
    public bool IsPrimitiveTypeKeyword => Kind is HelixTokenKind.IntKw or HelixTokenKind.LongKw
        or HelixTokenKind.FloatKw or HelixTokenKind.ByteKw or HelixTokenKind.DoubleKw
        or HelixTokenKind.CharKw or HelixTokenKind.BoolKw
        or HelixTokenKind.StringKw or HelixTokenKind.ObjectKw or HelixTokenKind.VoidKw;

    public override string ToString() => $"{Kind} '{Text}'";
}
