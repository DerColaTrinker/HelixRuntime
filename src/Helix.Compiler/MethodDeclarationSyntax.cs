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
    public BlockSyntax? Body { get; set; }

    public MethodDeclarationSyntax(TypeSyntax returnType, string name, BlockSyntax? body, SourceSpan span)
    {
        ReturnType = returnType;
        Name = name;
        Body = body;
        Span = span;
    }
}
