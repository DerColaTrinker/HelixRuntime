namespace Helix.Compiler;

/// <summary>
/// "namespace Demo { ... }" oder dateiweit "namespace Demo;".
/// Namespaces sind reine Namensräume – sie gruppieren Klassen für die
/// Vollnamenbildung ("Demo.Program"). Es gibt keine verschachtelbaren
/// Semantiken (wie in C# auch).
/// </summary>
public sealed class NamespaceDeclarationSyntax : SyntaxNode
{
    /// <summary>Der Namespace-Name (punktierte Bezeichnerkette).</summary>
    public string Name { get; }

    /// <summary>Direkt im Namespace enthaltene Klassen.</summary>
    public List<ClassDeclarationSyntax> Classes { get; } = new();

    /// <summary>Direkt im Namespace enthaltene enums.</summary>
    public List<EnumDeclarationSyntax> Enums { get; } = new();
    public List<InterfaceDeclarationSyntax> Interfaces { get; } = new();

    /// <summary>Verschachtelte Namespaces (z. B. "namespace A { namespace B { ... } }").</summary>
    public List<NamespaceDeclarationSyntax> Nested { get; } = new();

    /// <summary>true bei dateiweitem Namespace ("namespace Demo;").</summary>
    public bool IsFileScoped { get; set; }

    public NamespaceDeclarationSyntax(string name, SourceSpan span)
    {
        Name = name;
        Span = span;
    }
}
