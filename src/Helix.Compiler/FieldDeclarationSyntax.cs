namespace Helix.Compiler;

/// <summary>
/// Eine Felddeklaration: "private int count = 0;".
/// Unterstützt mehrere Deklaratoren ("int a, b;") und nur literale
/// Initialisierer (bewusste v1-Einschränkung).
/// </summary>
public sealed class FieldDeclarationSyntax : MemberDeclarationSyntax
{
    /// <summary>Typangabe des Feldes.</summary>
    public TypeSyntax Type { get; }

    /// <summary>Die deklarierten Variablen (Name + Initialisierer).</summary>
    public List<VariableDeclaratorSyntax> Declarators { get; } = new();

    public FieldDeclarationSyntax(TypeSyntax type, SourceSpan span)
    {
        Type = type;
        Span = span;
    }
}
