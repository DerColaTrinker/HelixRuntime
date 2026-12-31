namespace Helix.Compiler;

/// <summary>
/// Ein Parameter einer Methode: Typ und Name.
/// </summary>
public sealed class ParameterSyntax : SyntaxNode
{
    public TypeSyntax Type { get; }
    public string Name { get; }

    public ParameterSyntax(TypeSyntax type, string name, SourceSpan span)
    {
        Type = type;
        Name = name;
        Span = span;
    }
}
