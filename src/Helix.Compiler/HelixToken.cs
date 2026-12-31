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
    public string StringValue { get; }
    public SourceSpan Span { get; }

    public HelixToken(HelixTokenKind kind, string text, int intValue, string stringValue, SourceSpan span)
    {
        Kind = kind;
        Text = text;
        IntValue = intValue;
        StringValue = stringValue;
        Span = span;
    }

    /// <summary>Ist das Token eines der Typ-Schlüsselwörter (int, bool, ...)?</summary>
    public bool IsPrimitiveTypeKeyword => Kind is HelixTokenKind.IntKw or HelixTokenKind.BoolKw
        or HelixTokenKind.StringKw or HelixTokenKind.ObjectKw or HelixTokenKind.VoidKw;

    public override string ToString() => $"{Kind} '{Text}'";
}
