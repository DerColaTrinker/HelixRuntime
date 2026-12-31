namespace Helix.Compiler;

/// <summary>Lokale Variablendeklaration: "int summe = 0;".</summary>
public sealed class LocalDeclarationStatementSyntax : StatementSyntax
{
    public TypeSyntax Type { get; }
    public List<VariableDeclaratorSyntax> Declarators { get; } = new();

    public LocalDeclarationStatementSyntax(TypeSyntax type, SourceSpan span)
    {
        Type = type;
        Span = span;
    }
}
