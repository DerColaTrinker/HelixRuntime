namespace Helix.Compiler;

/// <summary>
/// Array-Erzeugung: "new int[10]" oder "new int[] { 1, 2, 3 }".
/// Genau eine der beiden Varianten ist vorhanden (Größe oder Initialisierer).
/// </summary>
public sealed class ArrayCreationExpressionSyntax : ExpressionSyntax
{
    /// <summary>Elementtyp (geschriebener Name).</summary>
    public string ElementType { get; }

    /// <summary>Größenausdruck (bei "new int[10]").</summary>
    public ExpressionSyntax? Size { get; }

    /// <summary>Initialisierer (bei "new int[] { ... }").</summary>
    public List<ExpressionSyntax>? Initializer { get; }

    /// <summary>Vom Binder aufgelöster Elementtyp (inkl. Typparameter).</summary>
    public TypeSymbol? BoundElementType { get; set; }

    public ArrayCreationExpressionSyntax(string elementType, ExpressionSyntax? size, List<ExpressionSyntax>? initializer, SourceSpan span)
    {
        ElementType = elementType;
        Size = size;
        Initializer = initializer;
        Span = span;
    }
}
