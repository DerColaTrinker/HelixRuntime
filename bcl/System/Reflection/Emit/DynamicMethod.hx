// Ein zur Laufzeit beschreibbarer Methoden-Container — das HCS-Äquivalent
// zu Reflection.Emit.DynamicMethod. Bytecode emittieren (Op + Operand-
// Formen), Labels verwalten und am Ende als Delegat ausführen lassen.
// Die VM führt das Ergebnis wie jede normale Methode aus.
namespace System.Reflection.Emit
{
    public class DynamicMethod
    {
        private int handle;
        private string name;
        private string returnTypeName;
        private string[] paramTypeNames;

        /// <summary>
        /// Erstellt einen neuen Methoden-Builder. Der Rückgabetyp und die
        /// Parametertypen sind Namen (wie die Typverweise im Bytecode).
        /// </summary>
        public DynamicMethod(string name, string returnTypeName, string[] paramTypeNames)
        {
            this.name = name;
            this.returnTypeName = returnTypeName;
            this.paramTypeNames = paramTypeNames;
            this.handle = DynamicMethodBuilder.Create(name, returnTypeName, paramTypeNames);
        }

        /// <summary>Emitiert einen Opcode ohne Operanden.</summary>
        public void Emit(OpCode op)
        {
            DynamicMethodBuilder.EmitOp(this.handle, (int)op);
        }

        /// <summary>Emitiert einen Opcode mit 16-Bit-Operand (LdLoc/StLoc/LdArg/LdcChar).</summary>
        public void EmitWithU16(OpCode op, int value)
        {
            DynamicMethodBuilder.EmitU16(this.handle, (int)op, value);
        }

        /// <summary>Emitiert einen Opcode mit 32-Bit-Operand (LdcI4).</summary>
        public void EmitWithI4(OpCode op, int value)
        {
            DynamicMethodBuilder.EmitI4(this.handle, (int)op, value);
        }

        /// <summary>Emitiert einen Opcode mit 32-Bit-Operand (Sprünge, NewArr, CastClass, IsInst).</summary>
        public void EmitWithU32(OpCode op, int value)
        {
            DynamicMethodBuilder.EmitU32(this.handle, (int)op, value);
        }

        /// <summary>Emitiert einen Opcode mit 64-Bit-Operand (LdcI8).</summary>
        public void EmitWithI8(OpCode op, long value)
        {
            DynamicMethodBuilder.EmitI8(this.handle, (int)op, value);
        }

        /// <summary>Emitiert einen Opcode mit Gleitkomma-Operand (LdcR8).</summary>
        public void EmitWithR8(OpCode op, double value)
        {
            DynamicMethodBuilder.EmitR8(this.handle, (int)op, value);
        }

        /// <summary>Emitiert einen Opcode mit String-Operand (LdcStr).</summary>
        public void EmitWithString(OpCode op, string value)
        {
            DynamicMethodBuilder.EmitString(this.handle, (int)op, value);
        }

        /// <summary>
        /// Emitiert einen Opcode mit Methoden-Referenz (NewObj/Call/CallVirt).
        /// Die Parametertyp-Namen steuern die Überladungs-Auflösung.
        /// </summary>
        public void EmitWithMethodRef(OpCode op, string className, string methodName, string[] paramTypeNames)
        {
            DynamicMethodBuilder.EmitMethodRef(this.handle, (int)op, className, methodName, paramTypeNames);
        }

        /// <summary>Emitiert einen Opcode mit Feld-Referenz (LdFld/StFld).</summary>
        public void EmitWithFieldRef(OpCode op, string className, string feldName)
        {
            DynamicMethodBuilder.EmitFieldRef(this.handle, (int)op, className, feldName);
        }

        /// <summary>Emitiert einen Opcode mit Typ-Referenz (CastClass/IsInst/NewArr).</summary>
        public void EmitWithTypeRef(OpCode op, string typName)
        {
            DynamicMethodBuilder.EmitTypeRef(this.handle, (int)op, typName);
        }

        /// <summary>Erzeugt eine neue Sprung-Marke.</summary>
        public int NewLabel()
        {
            return DynamicMethodBuilder.NewLabel(this.handle);
        }

        /// <summary>Setzt eine Marke auf die aktuelle Code-Position.</summary>
        public void MarkLabel(int label)
        {
            DynamicMethodBuilder.MarkLabel(this.handle, label);
        }

        /// <summary>Emitiert einen Sprung zu einer Marke (Ziel wird beim Abschluss eingesetzt).</summary>
        public void EmitBranch(OpCode op, int label)
        {
            DynamicMethodBuilder.EmitBranch(this.handle, (int)op, label);
        }

        /// <summary>
        /// Schließt die Methode ab und liefert einen Delegaten. Das Target
        /// wird zum this des generierten Codes (LdArg 0). Der Delegattyp
        /// wird per Namen angegeben; der Aufrufer castet das Ergebnis.
        /// </summary>
        public object CreateDelegate(string delegatTypeName, object target)
        {
            return DynamicMethodBuilder.CreateDelegate(this.handle, delegatTypeName, target);
        }
    }
}
