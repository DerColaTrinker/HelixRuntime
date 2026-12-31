namespace Helix.Compiler;

/// <summary>"try { ... } catch (Typ name) { ... } catch { ... }".</summary>
public sealed class TryStatementSyntax : StatementSyntax
{
    public BlockSyntax Body { get; }
    public List<CatchClauseSyntax> Catches { get; } = new();

    public TryStatementSyntax(BlockSyntax body, SourceSpan span)
    {
        Body = body;
        Span = span;
    }
}
