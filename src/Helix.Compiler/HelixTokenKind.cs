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
    DoubleLiteral,
    LongLiteral,
    CharLiteral,
    InterpolatedString,
    StringLiteral,

    // Schlüsselwörter
    NamespaceKw, UsingKw, ClassKw, StructKw, EnumKw, InterfaceKw,
    PublicKw, PrivateKw, InternalKw, ProtectedKw,
    StaticKw, VirtualKw, OverrideKw, AbstractKw, SealedKw,
    ReadOnlyKw, ConstKw, ExternKw, ParamsKw,
    GetKw, SetKw, ValueKw,
    ThisKw, BaseKw, NewKw,
    IfKw, ElseKw, WhileKw, DoKw, ForKw, ForeachKw, InKw, SwitchKw, CaseKw, DefaultKw,
    ReturnKw, BreakKw, ContinueKw,
    ThrowKw, TryKw, CatchKw, FinallyKw, IsKw,
    VoidKw, IntKw, LongKw, FloatKw, ByteKw, DoubleKw, CharKw, BoolKw, StringKw, ObjectKw,
    DelegateKw,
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
    Amp, Pipe, Caret, Tilde, // & | ^ ~ (bitweise Operatoren)
    DocComment,              // ///-Dokumentationskommentar (Text ohne ///)
    Arrow,                   // => (Lambda)
    TestKw,                  // test (Modifikator: Unit-Test-Methode/-Klasse)
    ExtensionKw,             // extension (Modifikator: Erweiterungsklasse)
    VarKw,                   // var (lokale Typ-Inferenz)
    OutKw,                   // out (Parameter-Modifikator)
    RefKw,                   // ref (Parameter-Modifikator)
    YieldKw,                 // yield (Iterator: yield return / yield break)
    PlusPlus, MinusMinus,    // ++ --
    Question,
    QuestionDot,             // ?. (Null-conditional)
    QuestionQuestion,        // ?? (Null-coalescing)                // ? (ternärer Operator)
}
