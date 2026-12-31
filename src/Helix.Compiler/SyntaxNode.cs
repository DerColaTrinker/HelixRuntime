namespace Helix.Compiler;

/// <summary>
/// Basisklasse aller Syntaxknoten. Jeder Knoten kennt seine Position im
/// Quelltext – daraus entstehen Diagnosen und Debug-Informationen.
/// </summary>
public abstract class SyntaxNode
{
    /// <summary>Position im Quelltext (vom Parser gesetzt).</summary>
    public SourceSpan Span { get; set; } = SourceSpan.None;
}
