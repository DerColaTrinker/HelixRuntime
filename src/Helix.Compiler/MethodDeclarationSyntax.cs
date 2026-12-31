namespace Helix.Compiler;

/// <summary>
/// Eine Methodendeklaration. Body ist null bei abstract- oder extern-Methoden
/// (dort steht stattdessen ein Semikolon).
/// </summary>
public sealed class MethodDeclarationSyntax : MemberDeclarationSyntax
{
    /// <summary>Rückgabetyp.</summary>
    public TypeSyntax ReturnType { get; }

    /// <summary>Methodenname.</summary>
    public string Name { get; }

    /// <summary>Parameter.</summary>
    public List<ParameterSyntax> Parameters { get; } = new();

    /// <summary>Methodenrumpf; null bei abstract/extern.</summary>
    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();
    public BlockSyntax? Body { get; set; }

    /// <summary>Typparameter ("T Max<T>(...)" -> ["T"]). Leer bei nicht-generischen Methoden.</summary>
    public List<string> TypeParameters { get; } = new();

    public MethodDeclarationSyntax(TypeSyntax returnType, string name, BlockSyntax? body, SourceSpan span)
    {
        ReturnType = returnType;
        Name = name;
        Body = body;
        Span = span;
    }
}
