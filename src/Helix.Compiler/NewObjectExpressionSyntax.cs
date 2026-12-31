namespace Helix.Compiler;

/// <summary>Objekterzeugung: "new Klasse(arg1, arg2)".</summary>
public sealed class NewObjectExpressionSyntax : ExpressionSyntax
{
    /// <summary>Geschriebener Klassenname.</summary>
    public string TypeName { get; }

    /// <summary>Konstruktor-Argumente.</summary>
    public List<ExpressionSyntax> Arguments { get; } = new();

    public NewObjectExpressionSyntax(string typeName, SourceSpan span)
    {
        TypeName = typeName;
        Span = span;
    }
}
