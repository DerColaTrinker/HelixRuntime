namespace Helix.Compiler;

/// <summary>Binärer Ausdruck: "a + b", "x == y", "a && b", ...</summary>
public sealed class BinaryExpressionSyntax : ExpressionSyntax
{
    public BinaryOperatorKind Op { get; }
    public ExpressionSyntax Left { get; }
    public ExpressionSyntax Right { get; }

    /// <summary>Vom Binder gefunden: eine überladene Operator-Methode
    /// ("op_Addition" o. ä.) – dann emittiert der Emitter einen Aufruf
    /// statt eines Opcode. null = eingebauter Operator.</summary>
    public MethodSymbol? BoundOperator { get; set; }

    public BinaryExpressionSyntax(BinaryOperatorKind op, ExpressionSyntax left, ExpressionSyntax right, SourceSpan span)
    {
        Op = op;
        Left = left;
        Right = right;
        Span = span;
    }
}
