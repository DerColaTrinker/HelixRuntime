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
        var errors = new List<string>();
        foreach (var method in def.Methods)
        {
            if (method.Code is null) continue;
            VerifyMethod(def, method, errors);
        }
        return errors;
    }

    private static void VerifyMethod(TypeDefinition def, MethodDefinition method, List<string> errors)
    {
        var code = method.Code!;
        int i = 0;
        while (i < code.Length)
        {
            int opPos = i;
            var op = (HelixOpCode)code[i];
            i++;
            if ((int)op > MaxOpcode)
            {
                errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Unbekannter Opcode {(int)op}.");
                return;
            }

            switch (op)
            {
                case HelixOpCode.LdcStr:
                case HelixOpCode.CallIntr:
                    if (!PraefixOk(code, ref i, 4, method, def, errors, opPos, "String-Tabelle")) { return; }
                    if (IsIndexOutOfRange(code, opPos, def.Strings.Count))
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: String-Index außerhalb der Tabelle ({def.Strings.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.LdLoc:
                case HelixOpCode.StLoc:
                case HelixOpCode.LdArg:
                case HelixOpCode.StArg:
                    if (!PraefixOk(code, ref i, 2, method, def, errors, opPos, "Slot")) { return; }
                    int slot = code[opPos + 1] | (code[opPos + 2] << 8);
                    if (slot >= method.LocalCount)
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Slot {slot} außerhalb ({method.LocalCount} Locals).");
                        return;
                    }
                    break;

                case HelixOpCode.Br:
                case HelixOpCode.BrTrue:
                case HelixOpCode.BrFalse:
                    if (!PraefixOk(code, ref i, 4, method, def, errors, opPos, "Sprungziel")) { return; }
                    int target = code[opPos + 1] | (code[opPos + 2] << 8) | (code[opPos + 3] << 16) | (code[opPos + 4] << 24);
                    if (target < 0 || target > code.Length)
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Sprungziel {target} außerhalb des Bytecodes ({code.Length} Bytes).");
                        return;
                    }
                    break;

                case HelixOpCode.LdFld:
                case HelixOpCode.StFld:
                case HelixOpCode.LdSFld:
                case HelixOpCode.StSFld:
                    if (!PraefixOk(code, ref i, 4, method, def, errors, opPos, "Feld-Referenz")) { return; }
                    if (IsIndexOutOfRange(code, opPos, def.FieldRefs.Count))
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Feld-Referenz außerhalb der Tabelle ({def.FieldRefs.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.NewArr:
                case HelixOpCode.CastClass:
                case HelixOpCode.IsInst:
                    if (!PraefixOk(code, ref i, 4, method, def, errors, opPos, "Typ-Referenz")) { return; }
                    if (IsIndexOutOfRange(code, opPos, def.TypeRefs.Count))
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Typ-Referenz außerhalb der Tabelle ({def.TypeRefs.Count} Einträge).");
                        return;
                    }
                    break;

                case HelixOpCode.NewObj:
                case HelixOpCode.Call:
                case HelixOpCode.CallVirt:
                case HelixOpCode.NewDelegate:
                    if (!PraefixOk(code, ref i, 4, method, def, errors, opPos, "Methoden-Referenz")) { return; }
                    if (IsIndexOutOfRange(code, opPos, def.MethodRefs.Count))
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Methoden-Referenz außerhalb der Tabelle ({def.MethodRefs.Count} Einträge).");
                        return;
                    }
                    break;

                default:
                    // Konstanten (LdcI4/I8/R8/Char) und 0-Operanden-Opcodes:
                    // nur die Operandenlänge überspringen.
                    i += HelixOpCodeInfo.OperandSize(op);
                    if (i > code.Length)
                    {
                        errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Abgeschnittener Operand.");
                        return;
                    }
                    break;
            }
        }

        foreach (var entry in method.Exceptions)
        {
            VerifyEntry(def, method.Name, entry, errors);
        }
    }

    private static void VerifyEntry(TypeDefinition def, string methodeName, ExceptionTableEntry entry, List<string> errors)
    {
        string wo = methodeName.Length == 0 ? def.FullName : $"{def.FullName}::{methodeName}";
        if (entry.TryStart < 0 || entry.TryEnd < entry.TryStart || entry.HandlerStart < 0)
        {
            errors.Add($"{wo}: Ungültige Exception-Bereiche (try [{entry.TryStart},{entry.TryEnd}), handler {entry.HandlerStart}).");
            return;
        }
        if (entry.CatchTypeRefIndex >= 0 && entry.CatchTypeRefIndex >= def.TypeRefs.Count)
        {
            errors.Add($"{wo}: Catch-Typ-Referenz außerhalb der Tabelle.");
        }
    }

    /// <summary>Prüft, dass noch <paramref name="count"/> Bytes folgen.</summary>
    private static bool PraefixOk(byte[] code, ref int i, int count, MethodDefinition method, TypeDefinition def, List<string> errors, int opPos, string was)
    {
        if (opPos + 1 + count > code.Length)
        {
            errors.Add($"{def.FullName}::{method.Name} @ {opPos}: Abgeschnittener Operand ({was}).");
            return false;
        }
        i += count;
        return true;
    }

    private static bool IsIndexOutOfRange(byte[] code, int opPos, int tabellengroesse)
    {
        int index = code[opPos + 1] | (code[opPos + 2] << 8) | (code[opPos + 3] << 16) | (code[opPos + 4] << 24);
        return index >= tabellengroesse;
    }
}
