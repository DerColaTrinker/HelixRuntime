namespace Helix.Compiler;

/// <summary>Klammerausdruck "(ausdruck)" – nur zur Gruppierung.</summary>
public sealed class ParenthesizedExpressionSyntax : ExpressionSyntax
{
    public ExpressionSyntax Inner { get; }

    public ParenthesizedExpressionSyntax(ExpressionSyntax inner, SourceSpan span)
    {
        Inner = inner;
        Span = span;
    }
}
