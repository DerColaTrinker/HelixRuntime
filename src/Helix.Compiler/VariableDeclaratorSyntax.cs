namespace Helix.Compiler;

/// <summary>
/// Ein einzelner Variablen-Deklarator innerhalb einer Feld- oder
/// lokalen Deklaration: Name plus optionaler Initialisierer ("int x = 5").
/// </summary>
public sealed class VariableDeclaratorSyntax : SyntaxNode
{
    public string Name { get; }
    public ExpressionSyntax? Initializer { get; }

    /// <summary>Vom Binder gesetzt: das Symbol der deklarierten lokalen Variable.</summary>
    public LocalSymbol? BoundSymbol { get; set; }

    public VariableDeclaratorSyntax(string name, ExpressionSyntax? initializer, SourceSpan span)
    {
        Name = name;
        Initializer = initializer;
        Span = span;
    }
}
