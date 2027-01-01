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

    /// <summary>true bei "out Typ name" — der Parameter ist eine OutRef&lt;T&gt;-Box.</summary>
    public bool IsOut { get; set; }

    /// <summary>true bei "ref Typ name" — semantisch wie out (Lesen zusätzlich erlaubt).</summary>
    public bool IsRef { get; set; }

    /// <summary>Optionaler Parameter: der Literal-Default oder null.</summary>
    public ExpressionSyntax? DefaultValue { get; set; }

    public ParameterSyntax(TypeSyntax type, string name, SourceSpan span)
    {
        Type = type;
        Name = name;
        Span = span;
    }
}
