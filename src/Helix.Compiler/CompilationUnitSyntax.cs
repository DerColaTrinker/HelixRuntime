namespace Helix.Compiler;

/// <summary>
/// Wurzelknoten einer übersetzten Datei: using-Direktiven sowie
/// Namespace- und Klassendeklarationen auf oberster Ebene.
/// </summary>
public sealed class CompilationUnitSyntax : SyntaxNode
{
    public List<UsingDirectiveSyntax> Usings { get; } = new();
    public List<NamespaceDeclarationSyntax> Namespaces { get; } = new();
    public List<ClassDeclarationSyntax> Classes { get; } = new();
    public List<EnumDeclarationSyntax> Enums { get; } = new();
    public List<InterfaceDeclarationSyntax> Interfaces { get; } = new();
}
