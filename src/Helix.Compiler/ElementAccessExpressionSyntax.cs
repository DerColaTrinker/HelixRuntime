namespace Helix.Compiler;

/// <summary>Elementzugriff: "array[index]" oder Indexer "liste[index]".</summary>
public sealed class ElementAccessExpressionSyntax : ExpressionSyntax
{
    public ExpressionSyntax Receiver { get; }
    public ExpressionSyntax Index { get; }

    public ElementAccessExpressionSyntax(ExpressionSyntax receiver, ExpressionSyntax index, SourceSpan span)
    {
        Receiver = receiver;
        Index = index;
        Span = span;
    }
}
