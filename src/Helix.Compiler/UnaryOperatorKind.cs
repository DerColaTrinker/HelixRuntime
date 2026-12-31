namespace Helix.Compiler;

/// <summary>Art eines unären Operators.</summary>
public enum UnaryOperatorKind
{
    Not,    // !x
    Minus,  // -x
    Tilde,  // ~x (bitweises Nicht)
}
