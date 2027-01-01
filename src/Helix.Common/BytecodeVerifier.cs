namespace Helix.Common;

/// <summary>
/// Bytecode-Verifikation: prüft ein geladenes Typ-Definitionspaket auf
/// Strukturfehler, BEVOR die VM es ausführt — unbekannte Opcodes,
/// Referenz-Indizes außerhalb der Tabellen, abgeschnittene Operanden,
/// Sprungziele außerhalb des Bytecodes und Exception-Bereiche außerhalb
/// des Codes. Das schützt vor korrupten/manipulierten Archiven (und
/// fängt Build-Fehler früh).
/// </summary>
public static class BytecodeVerifier
{
    /// <summary>Höchster definierter Opcode (GeneratorFrame).</summary>
    private const int MaxOpcode = 56;

    /// <summary>
    /// Prüft alle Methoden eines Typs und liefert Fehlermeldungen
    /// (leer = gültig).
    /// </summary>
    public static List<string> Verify(TypeDefinition def)
    {
        var fehler = new List<string>();
        foreach (var methode in def.Methods)
        {
            if (methode.Code is null) continue;
            PruefeMethode(def, methode, fehler);
        }
        return fehler;
    }

    private static void PruefeMethode(TypeDefinition def, MethodDefinition methode, List<string> fehler)
    {
        var code = methode.Code!;
        int i = 0;
        while (i < code.Length)
        {
            int opPos = i;
            var op = (HelixOpCode)code[i];
            i++;
            if ((int)op > MaxOpcode)
            {
                fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Unbekannter Opcode {(int)op}.");
                return;
            }

            switch (op)
            {
                case HelixOpCode.LdcStr:
                case HelixOpCode.CallIntr:
                    if (!PraefixOk(code, ref i, 4, methode, def, fehler, opPos, "String-Tabelle")) { return; }
                    if (IndexZuGross(code, opPos, def.Strings.Count))
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: String-Index außerhalb der Tabelle ({def.Strings.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.LdLoc:
                case HelixOpCode.StLoc:
                case HelixOpCode.LdArg:
                case HelixOpCode.StArg:
                    if (!PraefixOk(code, ref i, 2, methode, def, fehler, opPos, "Slot")) { return; }
                    int slot = code[opPos + 1] | (code[opPos + 2] << 8);
                    if (slot >= methode.LocalCount)
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Slot {slot} außerhalb ({methode.LocalCount} Locals).");
                        return;
                    }
                    break;

                case HelixOpCode.Br:
                case HelixOpCode.BrTrue:
                case HelixOpCode.BrFalse:
                    if (!PraefixOk(code, ref i, 4, methode, def, fehler, opPos, "Sprungziel")) { return; }
                    int ziel = code[opPos + 1] | (code[opPos + 2] << 8) | (code[opPos + 3] << 16) | (code[opPos + 4] << 24);
                    if (ziel < 0 || ziel > code.Length)
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Sprungziel {ziel} außerhalb des Bytecodes ({code.Length} Bytes).");
                        return;
                    }
                    break;

                case HelixOpCode.LdFld:
                case HelixOpCode.StFld:
                case HelixOpCode.LdSFld:
                case HelixOpCode.StSFld:
                    if (!PraefixOk(code, ref i, 4, methode, def, fehler, opPos, "Feld-Referenz")) { return; }
                    if (IndexZuGross(code, opPos, def.FieldRefs.Count))
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Feld-Referenz außerhalb der Tabelle ({def.FieldRefs.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.NewArr:
                case HelixOpCode.CastClass:
                case HelixOpCode.IsInst:
                    if (!PraefixOk(code, ref i, 4, methode, def, fehler, opPos, "Typ-Referenz")) { return; }
                    if (IndexZuGross(code, opPos, def.TypeRefs.Count))
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Typ-Referenz außerhalb der Tabelle ({def.TypeRefs.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.NewObj:
                case HelixOpCode.Call:
                case HelixOpCode.CallVirt:
                case HelixOpCode.NewDelegate:
                    if (!PraefixOk(code, ref i, 4, methode, def, fehler, opPos, "Methoden-Referenz")) { return; }
                    if (IndexZuGross(code, opPos, def.MethodRefs.Count))
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Methoden-Referenz außerhalb der Tabelle ({def.MethodRefs.Count} Einträge).");
                        return;
                    }
                    break;

                default:
                    // Konstanten (LdcI4/I8/R8/Char) und 0-Operanden-Opcodes:
                    // nur die Operandenlänge überspringen.
                    i += HelixOpCodeInfo.OperandSize(op);
                    if (i > code.Length)
                    {
                        fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Abgeschnittener Operand.");
                        return;
                    }
                    break;
            }
        }

        foreach (var eintrag in methode.Exceptions)
        {
            PruefeEintrag(def, methode.Name, eintrag, fehler);
        }
    }

    private static void PruefeEintrag(TypeDefinition def, string methodeName, ExceptionTableEntry eintrag, List<string> fehler)
    {
        string wo = methodeName.Length == 0 ? def.FullName : $"{def.FullName}::{methodeName}";
        if (eintrag.TryStart < 0 || eintrag.TryEnd < eintrag.TryStart || eintrag.HandlerStart < 0)
        {
            fehler.Add($"{wo}: Ungültige Exception-Bereiche (try [{eintrag.TryStart},{eintrag.TryEnd}), handler {eintrag.HandlerStart}).");
            return;
        }
        if (eintrag.CatchTypeRefIndex >= 0 && eintrag.CatchTypeRefIndex >= def.TypeRefs.Count)
        {
            fehler.Add($"{wo}: Catch-Typ-Referenz außerhalb der Tabelle.");
        }
    }

    /// <summary>Prüft, dass noch <paramref name="anzahl"/> Bytes folgen.</summary>
    private static bool PraefixOk(byte[] code, ref int i, int anzahl, MethodDefinition methode, TypeDefinition def, List<string> fehler, int opPos, string was)
    {
        if (opPos + 1 + anzahl > code.Length)
        {
            fehler.Add($"{def.FullName}::{methode.Name} @ {opPos}: Abgeschnittener Operand ({was}).");
            return false;
        }
        i += anzahl;
        return true;
    }

    private static bool IndexZuGross(byte[] code, int opPos, int tabellengroesse)
    {
        int index = code[opPos + 1] | (code[opPos + 2] << 8) | (code[opPos + 3] << 16) | (code[opPos + 4] << 24);
        return index >= tabellengroesse;
    }
}
