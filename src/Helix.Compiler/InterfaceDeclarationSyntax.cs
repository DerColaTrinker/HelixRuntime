namespace Helix.Compiler;

/// <summary>
/// Eine Interface-Deklaration: "interface IEnumerable { IEnumerator GetEnumerator(); }".
/// Member sind Methoden ohne Rumpf und Properties ohne Accessor-Rümpfe.
/// </summary>
public sealed class InterfaceDeclarationSyntax : SyntaxNode
{
    public string Name { get; set; } = "";

    /// <summary>Typparameter-Namen ("interface IEnumerable<T>" -> ["T"]).</summary>
    public List<string> TypeParameters { get; } = new();

    /// <summary>Von anderen Interfaces geerbte Member (interface I2 : I1).</summary>
    public List<string> BaseInterfaceNames { get; } = new();

    public List<MethodDeclarationSyntax> Methods { get; } = new();
    public List<PropertyDeclarationSyntax> Properties { get; } = new();

    /// <summary>public interface (Standard: internal).</summary>
    public bool IsPublic { get; set; }

    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();

    public InterfaceDeclarationSyntax(SourceSpan span)
    {
        Span = span;
    }
}
