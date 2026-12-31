namespace Helix.Compiler;

/// <summary>
/// Ein Bezeichner-Ausdruck: lokale Variable, Parameter, Feld, Property,
/// Typname (für statische Zugriffe) oder eingebauter Name.
/// </summary>
public sealed class IdentifierExpressionSyntax : ExpressionSyntax
{
    public string Name { get; }

    public IdentifierExpressionSyntax(string name, SourceSpan span)
    {
        Name = name;
        Span = span;
    }
}
