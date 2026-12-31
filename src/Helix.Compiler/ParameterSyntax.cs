namespace Helix.Compiler;

/// <summary>
/// Ein Parameter einer Methode: Typ und Name.
/// </summary>
public sealed class ParameterSyntax : SyntaxNode
{
    public TypeSyntax Type { get; }
    public string Name { get; }

    /// <summary>"params int[] werte" – nur beim letzten Parameter zulässig.</summary>
    public bool IsParams { get; set; }

    /// <summary>Optionaler Parameter: der Literal-Default oder null.</summary>
    public ExpressionSyntax? DefaultValue { get; set; }

    public ParameterSyntax(TypeSyntax type, string name, SourceSpan span)
    {
        Type = type;
        Name = name;
        Span = span;
    }
}
