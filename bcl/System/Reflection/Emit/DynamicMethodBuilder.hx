// Die rohen Emit-Intrinsics (die VM-Brücke für System.Reflection.Emit).
// Die Handles sind Indizes in die Builder-Liste der VM; der Bytecode und
// die Referenz-Tabellen leben im Builder-Zustand.
namespace System.Reflection.Emit
{
    public static class DynamicMethodBuilder
    {
        /// <summary>Erstellt einen Builder (Rückgabe: Handle).</summary>
        public static extern int Create(string name, string returnTypeName, string[] paramTypeNames);

        /// <summary>Emitiert einen Opcode ohne Operanden.</summary>
        public static extern void EmitOp(int handle, int op);

        /// <summary>Emitiert einen Opcode mit 16-Bit-Operand.</summary>
        public static extern void EmitU16(int handle, int op, int value);

        /// <summary>Emitiert einen Opcode mit 32-Bit-Operand (Vorzeichen).</summary>
        public static extern void EmitI4(int handle, int op, int value);

        /// <summary>Emitiert einen Opcode mit 32-Bit-Operand (ohne Vorzeichen).</summary>
        public static extern void EmitU32(int handle, int op, int value);

        /// <summary>Emitiert einen Opcode mit 64-Bit-Operand.</summary>
        public static extern void EmitI8(int handle, int op, long value);

        /// <summary>Emitiert einen Opcode mit Gleitkomma-Operand.</summary>
        public static extern void EmitR8(int handle, int op, double value);

        /// <summary>Emitiert einen Opcode mit String-Operand (LdcStr).</summary>
        public static extern void EmitString(int handle, int op, string value);

        /// <summary>Emitiert einen Opcode mit Methoden-Referenz (NewObj/Call/CallVirt).</summary>
        public static extern void EmitMethodRef(int handle, int op, string className, string methodName, string[] paramTypeNames);

        /// <summary>Emitiert einen Opcode mit Feld-Referenz (LdFld/StFld).</summary>
        public static extern void EmitFieldRef(int handle, int op, string className, string feldName);

        /// <summary>Emitiert einen Opcode mit Typ-Referenz (CastClass/IsInst/NewArr).</summary>
        public static extern void EmitTypeRef(int handle, int op, string typName);

        /// <summary>Erzeugt eine neue Sprung-Marke (Rückgabe: Label-Id).</summary>
        public static extern int NewLabel(int handle);

        /// <summary>Setzt eine Marke auf die aktuelle Position.</summary>
        public static extern void MarkLabel(int handle, int label);

        /// <summary>Emitiert einen Sprung zu einer Marke.</summary>
        public static extern void EmitBranch(int handle, int op, int label);

        /// <summary>
        /// Schließt die Methode ab (Sprung-Platzhalter auflösen) und liefert
        /// einen Delegaten. Das Target wird zum this des generierten Codes.
        /// </summary>
        public static extern object CreateDelegate(int handle, string delegatTypeName, object target);
    }
}
