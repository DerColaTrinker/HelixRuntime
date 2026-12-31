namespace Helix.Common;

/// <summary>
/// Statische Informationen zu den Opcodes: wie viele Bytes Operanden jede
/// Instruktion hinter dem Opcode-Byte belegt. Die Runtime braucht das zum
/// Dekodieren, der Emitter zum Berechnen von Sprungzielen.
/// </summary>
public static class HelixOpCodeInfo
{
    /// <summary>
    /// Liefert die Größe der Operanden (in Bytes) hinter dem Opcode-Byte.
    /// Sprünge benutzen absolute u32-Ziele, Referenzen sind u32-Indizes in
    /// die Tabellen der Typdatei, lokale Variablen u16-Slots.
    /// </summary>
    public static int OperandSize(HelixOpCode op) => op switch
    {
        HelixOpCode.LdcI4 => 4,                       // int32
        HelixOpCode.LdcR8 => 8,                       // float64 (IEEE 754)
        HelixOpCode.LdcChar => 2,                     // u16 Codepunkt
        HelixOpCode.LdcStr => 4,                      // u32 String-Index
        HelixOpCode.LdLoc or HelixOpCode.StLoc
            or HelixOpCode.LdArg or HelixOpCode.StArg => 2,   // u16 Slot
        HelixOpCode.Br or HelixOpCode.BrTrue or HelixOpCode.BrFalse => 4, // u32 Ziel
        HelixOpCode.LdFld or HelixOpCode.StFld
            or HelixOpCode.LdSFld or HelixOpCode.StSFld => 4, // u32 Feld-Referenz
        HelixOpCode.NewArr or HelixOpCode.CastClass or HelixOpCode.IsInst => 4, // u32 Typ-Referenz
        HelixOpCode.NewObj or HelixOpCode.Call or HelixOpCode.CallVirt => 4,    // u32 Methoden-Referenz
        HelixOpCode.CallIntr => 4,                    // u32 String-Index (Intrinsic-Name)
        HelixOpCode.Dup2 => 0,
        HelixOpCode.LdcI8 => 8,                       // int64
        HelixOpCode.NewDelegate => 4,                 // Methodenreferenz
        HelixOpCode.CallDelegate => 0,
        HelixOpCode.And or HelixOpCode.Or or HelixOpCode.Xor => 0,
        HelixOpCode.Not or HelixOpCode.Shl or HelixOpCode.Shr => 0,
        _ => 0,
    };
}
