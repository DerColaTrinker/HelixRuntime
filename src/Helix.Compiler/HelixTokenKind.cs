namespace Helix.Compiler;

/// <summary>
/// Art eines Tokens. Eigene Enumeration statt char-Klassen, damit der Parser
/// gut lesbar arbeiten kann (z. B. TokenKind.If statt "== 'i'").
/// </summary>
public enum HelixTokenKind
{
    EndOfFile,
    Identifier,
    IntLiteral,
    StringLiteral,

    // Schlüsselwörter
    NamespaceKw, UsingKw, ClassKw,
    PublicKw, PrivateKw, InternalKw, ProtectedKw,
    StaticKw, VirtualKw, OverrideKw, AbstractKw, SealedKw,
    ReadOnlyKw, ConstKw, ExternKw,
    GetKw, SetKw, ValueKw,
    ThisKw, BaseKw, NewKw,
    IfKw, ElseKw, WhileKw, ForKw,
    ReturnKw, BreakKw, ContinueKw,
    ThrowKw, TryKw, CatchKw, IsKw,
    VoidKw, IntKw, BoolKw, StringKw, ObjectKw,
    TrueKw, FalseKw, NullKw,

    // Satzzeichen und Operatoren
    LBrace, RBrace,          // { }
    LParen, RParen,          // ( )
    LBracket, RBracket,      // [ ]
    Semicolon, Comma, Dot, Colon,
    Plus, Minus, Star, Slash, Percent,
    Assign,                  // =
    PlusAssign, MinusAssign, StarAssign, SlashAssign, PercentAssign,
    Eq, Ne, Lt, Gt, Le, Ge,  // == != < > <= >=
    AndAnd, OrOr, Not,       // && || !
    PlusPlus, MinusMinus,    // ++ --
    Question,                // ? (ternärer Operator)
}
