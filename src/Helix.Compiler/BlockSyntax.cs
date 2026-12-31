namespace Helix.Compiler;

/// <summary>Ein Block: "{ anweisung; anweisung; }".</summary>
public sealed class BlockSyntax : StatementSyntax
{
    public List<StatementSyntax> Statements { get; } = new();
}
