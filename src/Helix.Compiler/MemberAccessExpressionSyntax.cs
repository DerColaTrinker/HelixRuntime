namespace Helix.Compiler;

/// <summary>Member-Zugriff: "objekt.Feld", "Typ.Methode", "this.x", "base.M".</summary>
public sealed class MemberAccessExpressionSyntax : ExpressionSyntax
{
    public ExpressionSyntax Receiver { get; }
    public string MemberName { get; }

    public MemberAccessExpressionSyntax(ExpressionSyntax receiver, string memberName, SourceSpan span)
    {
        Receiver = receiver;
        MemberName = memberName;
        Span = span;
    }
}
