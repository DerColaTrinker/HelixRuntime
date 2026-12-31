namespace Helix.Compiler;

/// <summary>
/// Ein Accessor einer Property (get oder set). Body == null bedeutet
/// Auto-Accessor ("{ get; set; }") – der Compiler erzeugt dann den Rumpf.
/// </summary>
public sealed class AccessorDeclarationSyntax : SyntaxNode
{
    public HelixTokenKind Kind { get; }   // GetKw oder SetKw

    /// <summary>Modifier des Accessors (z. B. "private set").</summary>
    public List<HelixToken> Modifiers { get; } = new();

    /// <summary>Rumpf; null bei Auto-Accessor.</summary>
    public BlockSyntax? Body { get; set; }

    public AccessorDeclarationSyntax(HelixTokenKind kind, BlockSyntax? body, SourceSpan span)
    {
        Kind = kind;
        Body = body;
        Span = span;
    }
}
