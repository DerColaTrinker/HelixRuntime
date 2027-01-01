namespace Helix.Compiler;

/// <summary>Art eines binären Operators (in Parse-Reihenfolge der Bindung).</summary>
public enum BinaryOperatorKind
{
    OrOr,               // ||  (Kurzschluss)
    AndAnd,             // &&  (Kurzschluss)
    Eq, Ne,             // == !=
    Lt, Gt, Le, Ge,     // < > <= >=
    Add, Sub,           // + -
    Mul, Div, Mod,      // * / %
    Shl, Shr,           // << >> (Verschiebung)
    NullCoalescing,     // ?? (Null-coalescing)
    BitAnd, BitOr, BitXor,  // & | ^ (bitweise)
}
