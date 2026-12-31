namespace Helix.Compiler;

/// <summary>
/// Basisklasse aller Klassen-Member (Feld, Methode, Konstruktor, Property).
/// </summary>
public abstract class MemberDeclarationSyntax : SyntaxNode
{
    /// <summary>Die geschriebenen Modifier-Token.</summary>
    public List<HelixToken> Modifiers { get; } = new();
}
