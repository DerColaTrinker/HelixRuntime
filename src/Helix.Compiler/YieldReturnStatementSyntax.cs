namespace Helix.Compiler;

/// <summary>"yield return ausdruck;" — liefert ein Element und friert den
/// Iterator bis zum nächsten MoveNext ein (nur in Iterator-Methoden erlaubt:
/// Rückgabetyp IEnumerable&lt;T&gt;/IEnumerator&lt;T&gt;).</summary>
public sealed class YieldReturnStatementSyntax : StatementSyntax
{
    public required ExpressionSyntax Expression { get; init; }
}
