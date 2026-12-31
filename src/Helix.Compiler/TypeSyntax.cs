namespace Helix.Compiler;

/// <summary>
/// Eine Typangabe im Quelltext, z. B. "int", "System.Console", "Greeter[]".
/// Der Parser speichert nur den geschriebenen Namen; der Binder löst ihn auf.
/// </summary>
public sealed class TypeSyntax : SyntaxNode
{
    /// <summary>Der geschriebene Name (punktierte Bezeichnerkette oder Schlüsselwort).</summary>
    public string Name { get; }

    /// <summary>true, wenn "[]" angehängt wurde (1-dimensionales Array).</summary>
    public bool IsArray { get; }

    public TypeSyntax(string name, bool isArray, SourceSpan span)
    {
        Name = name;
        IsArray = isArray;
        Span = span;
    }
}
