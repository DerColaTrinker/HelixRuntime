namespace Helix.Common;

/// <summary>
/// Die Instruktionen des Helix-Bytecodes.
///
/// Der Bytecode ist stapelbasiert (wie die JVM / CLR): Operanden werden auf
/// einem Auswertungsstapel abgelegt, Instruktionen nehmen ihre Werte von dort.
/// Die Operanden der Instruktionen selbst (z. B. lokale Variablen-Indizes)
/// stehen als feste Bytes direkt hinter dem Opcode.
/// </summary>
public enum HelixOpCode : byte
{
    // ---- Stapelverwaltung -------------------------------------------------
    Nop = 0,        // tut nichts (Platzhalter)
    Pop = 1,        // entfernt den obersten Stapelwert
    Dup = 2,        // dupliziert den obersten Stapelwert

    // ---- Konstanten --------------------------------------------------------
    LdcI4 = 3,      // lädt eine 32-Bit-Ganzzahl (Operand: int32)
    LdcStr = 4,     // lädt einen String (Operand: Index in die String-Tabelle)
    LdcNull = 5,    // lädt die Null-Referenz

    // ---- Lokale Variablen und Parameter -----------------------------------
    LdLoc = 6,      // lädt eine lokale Variable (Operand: u16 Slot)
    StLoc = 7,      // speichert in eine lokale Variable (Operand: u16 Slot)
    LdArg = 8,      // lädt einen Parameter (Operand: u16 Index; bei Instanzmethoden ist 0 = this)
    StArg = 9,      // überschreibt einen Parameter (Operand: u16 Index)

    // ---- Arithmetik --------------------------------------------------------
    Add = 10,       // Addition; wenn ein Operand ein String ist: Verkettung
    Sub = 11,       // Subtraktion
    Mul = 12,       // Multiplikation
    Div = 13,       // Division (Division durch 0 -> DivideByZeroException)
    Mod = 14,       // Restwert (Modulo)
    Neg = 15,       // Vorzeichenwechsel

    // ---- Vergleiche ---------------------------------------------------------
    Eq = 16,        // gleich (int/int, bool/bool, string/string nach Wert, sonst Referenz)
    Ne = 17,        // ungleich
    Lt = 18,        // kleiner (nur int)
    Gt = 19,        // größer (nur int)
    Le = 20,        // kleiner oder gleich (nur int)
    Ge = 21,        // größer oder gleich (nur int)

    // ---- Steuerfluss ---------------------------------------------------------
    Br = 22,        // Sprung (Operand: u32 absolutes Ziel im Bytecode)
    BrTrue = 23,    // Sprung, wenn der oberste Wert true ist (Wert wird gepoppt)
    BrFalse = 24,   // Sprung, wenn der oberste Wert false ist (Wert wird gepoppt)

    // ---- Objektfelder ---------------------------------------------------------
    LdFld = 25,     // Feld lesen (poppt Empfänger-Objekt)
    StFld = 26,     // Feld schreiben (poppt Wert und Empfänger-Objekt)
    LdSFld = 27,    // statisches Feld lesen
    StSFld = 28,    // statisches Feld schreiben (poppt Wert)

    // ---- Arrays ---------------------------------------------------------
    NewArr = 29,    // Array erzeugen (poppt Länge; Operand: Typreferenz des Elementtyps)
    LdElem = 30,    // Element lesen (poppt Index und Array)
    StElem = 31,    // Element schreiben (poppt Wert, Index und Array)
    LdLen = 32,     // Array-Länge lesen (poppt Array)

    // ---- Aufrufe ---------------------------------------------------------
    NewObj = 33,    // Objekt erzeugen und Konstruktor aufrufen (poppt Konstruktor-Argumente)
    Call = 34,      // nicht-virtueller Aufruf (statisch, base-Aufruf)
    CallVirt = 35,  // virtueller Aufruf (poppt Argumente und Empfänger)
    Ret = 36,       // Rückkehr aus der Methode (bei nicht-void: Wert oben auf dem Stapel)

    // ---- Ausnahmen ---------------------------------------------------------
    Throw = 37,     // löst die Ausnahme aus, die oben auf dem Stapel liegt

    // ---- Typumwandlungen ---------------------------------------------------------
    CastClass = 38, // Explizite Umwandlung (T)obj; scheitert -> InvalidCastException
    IsInst = 39,    // Typprobe "obj is T" -> bool

    // ---- Intrinsics ---------------------------------------------------------
    CallIntr = 40,  // native Funktion der Runtime aufrufen (Operand: Name in String-Tabelle)

    // ---- Boolsche Konstanten -------------------------------------------------
    // bool ist in der VM ein echter .NET-Boolean (kein int wie bei Java),
    // daher gibt es eigene Opcodes für true/false.
    LdcTrue = 41,
    LdcFalse = 42,

    // ---- double/char (B2) -------------------------------------------------
    LdcR8 = 43,     // lädt eine 64-Bit-Gleitkommazahl (Operand: 8 Bytes IEEE)
    LdcChar = 44,   // lädt ein Zeichen (Operand: u16 Codepunkt)

    // ---- Stapelverdopplung (B6) -------------------------------------------------
    Dup2 = 45,      // dupliziert die obersten zwei Stapelwerte

    // ---- 64-Bit-Ganzzahlen (long) ----
    LdcI8 = 46,     // lädt eine 64-Bit-Ganzzahl (Operand: 8 Bytes)

    // ---- Delegates (Methoden als Werte) ----
    NewDelegate = 47,   // erzeugt einen Delegaten (Operand: Methodenreferenz;
                        // bei Instanzmethoden wird der Empfänger vom Stapel genommen)
    CallDelegate = 48,  // ruft einen Delegaten auf (poppt Delegat + Argumente)

    // ---- Bitweise Operationen (int/long; byte/char werden promoted) ----
    And = 49,       // bitweises Und
    Or = 50,        // bitweises Oder
    Xor = 51,       // bitweises Exklusiv-Oder
    Not = 52,       // bitweises Nicht (unär, ~x)
    Shl = 53,       // Verschiebung nach links (a << b)
    Shr = 54,       // Verschiebung nach rechts, signenerhaltend (a >> b)

    // ---- Generatoren (yield) ------------------------------------------------
    YieldReturn = 55,    // yield return: Wert liefern und den Frame einfrieren;
                         // MoveNext setzt genau hier fort. poppt den Wert.
    GeneratorFrame = 56, // Erste Instruktion einer Iterator-Methode: markiert
                         // den Rumpf als Generator (beim Aufruf wird der
                         // Zustand verpackt, nicht ausgeführt). Kein Operand.
}
