namespace Helix.Compiler;

/// <summary>
/// "using System;" – macht Typen aus einem Namespace per Kurzname verfügbar.
/// </summary>
public sealed class UsingDirectiveSyntax : SyntaxNode
{
    /// <summary>Der importierte Namespace (punktierte Bezeichnerkette).</summary>
    public string Name { get; }

    public UsingDirectiveSyntax(string name, SourceSpan span)
    {
        Name = name;
        Span = span;
    }
}
