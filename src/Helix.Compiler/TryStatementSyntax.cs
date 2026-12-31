namespace Helix.Compiler;

/// <summary>"try { ... } catch (Typ name) { ... } catch { ... }".</summary>
public sealed class TryStatementSyntax : StatementSyntax
{
    public BlockSyntax Body { get; }
    public List<CatchClauseSyntax> Catches { get; } = new();

    /// <summary>finally-Block oder null (try/catch ohne finally).</summary>
    public BlockSyntax? Finally { get; set; }

    public TryStatementSyntax(BlockSyntax body, SourceSpan span)
    {
        Body = body;
        Span = span;
    }
}
