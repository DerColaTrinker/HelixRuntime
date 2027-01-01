// Kompiliert einen Ausdrucksbaum in HCS-Bytecode — über DynamicMethod
// (System.Reflection.Emit). Das ist die BCL-Seite des Compile()-Pfads:
// Die VM stellt nur die rohen Emit-Primitive; dieser Walk übersetzt die
// Knoten (typsicher per is/Cast) in Bytecode. Das Laufzeit-Äquivalent
// zum LambdaCompiler in .NET.
using System.Reflection.Emit;

namespace System.Linq.Expressions
{
    public static class RuntimeTreeCompiler
    {
        /// <summary>
        /// Kompiliert den Baum in eine ausführbare Methode. Das this des
        /// generierten Codes ist die Display-Instanz des Lambda-Kontexts
        /// (erfasste Variablen = Felder der Display-Klasse).
        /// </summary>
        public static T Compile<T>(Expression<T> baum)
        {
            object display = FindeDisplayInstanz(baum);

            ParameterExpression[] parameter = baum.Parameters;
            string[] paramTypeNames = new string[parameter.Length];
            for (int i = 0; i < parameter.Length; i++)
            {
                paramTypeNames[i] = parameter[i].TypeName;
            }

            DynamicMethod methode = new DynamicMethod("CompileInvoke", baum.Body.TypeName, paramTypeNames);
            Emit(baum.Body, methode, parameter);
            methode.Emit(OpCode.Ret);
            return (T)methode.CreateDelegate(baum.TypeName, display);
        }

        private static void Emit(Expression knoten, DynamicMethod methode, ParameterExpression[] parameter)
        {
            if (knoten is BinaryExpression)
            {
                BinaryExpression bin = (BinaryExpression)knoten;
                if (bin.NodeType == ExpressionType.AndAlso || bin.NodeType == ExpressionType.OrElse)
                {
                    // Kurzschluss: linker Wert bleibt liegen, rechter nur bei Bedarf.
                    int endMarke = methode.NewLabel();
                    Emit(bin.Left, methode, parameter);
                    methode.Emit(OpCode.Dup);
                    methode.EmitBranch(bin.NodeType == ExpressionType.AndAlso ? OpCode.BrFalse : OpCode.BrTrue, endMarke);
                    methode.Emit(OpCode.Pop);
                    Emit(bin.Right, methode, parameter);
                    methode.MarkLabel(endMarke);
                    return;
                }
                Emit(bin.Left, methode, parameter);
                Emit(bin.Right, methode, parameter);
                methode.Emit(BinaryOpCode(bin.NodeType));
                return;
            }

            if (knoten is UnaryExpression)
            {
                UnaryExpression un = (UnaryExpression)knoten;
                Emit(un.Operand, methode, parameter);
                if (un.NodeType == ExpressionType.Not)
                {
                    // bool-Negation über Sprung-Tanz (die VM-Not ist bitweise).
                    int trueMarke = methode.NewLabel();
                    int endMarke = methode.NewLabel();
                    methode.EmitBranch(OpCode.BrTrue, trueMarke);
                    methode.Emit(OpCode.LdcTrue);
                    methode.EmitBranch(OpCode.Br, endMarke);
                    methode.MarkLabel(trueMarke);
                    methode.Emit(OpCode.LdcFalse);
                    methode.MarkLabel(endMarke);
                }
                else if (un.NodeType == ExpressionType.Negate)
                {
                    methode.Emit(OpCode.Neg);
                }
                else
                {
                    methode.EmitWithTypeRef(OpCode.CastClass, un.TypeName);
                }
                return;
            }

            if (knoten is ConditionalExpression)
            {
                ConditionalExpression cond = (ConditionalExpression)knoten;
                Emit(cond.Test, methode, parameter);
                int elseMarke = methode.NewLabel();
                int endMarke = methode.NewLabel();
                methode.EmitBranch(OpCode.BrFalse, elseMarke);
                Emit(cond.IfTrue, methode, parameter);
                methode.EmitBranch(OpCode.Br, endMarke);
                methode.MarkLabel(elseMarke);
                Emit(cond.IfFalse, methode, parameter);
                methode.MarkLabel(endMarke);
                return;
            }

            if (knoten is MemberExpression)
            {
                MemberExpression member = (MemberExpression)knoten;
                if (member.Target == null)
                {
                    throw new InvalidOperationException(
                        "Compile(): Statische Member-Ausdrücke werden in Bäumen nicht unterstützt.");
                }
                Emit(member.Target, methode, parameter);
                methode.EmitWithFieldRef(OpCode.LdFld, member.Target.TypeName, member.MemberName);
                return;
            }

            if (knoten is TypeBinaryExpression)
            {
                TypeBinaryExpression typBin = (TypeBinaryExpression)knoten;
                Emit(typBin.Operand, methode, parameter);
                methode.EmitWithTypeRef(OpCode.IsInst, typBin.CheckTypeName);
                return;
            }

            if (knoten is IndexExpression)
            {
                IndexExpression index = (IndexExpression)knoten;
                Emit(index.Object, methode, parameter);
                for (int i = 0; i < index.Arguments.Length; i++)
                {
                    Emit(index.Arguments[i], methode, parameter);
                }
                string objektKlasse = index.Object.TypeName;
                string[] paramNamen = ArgumentTypNamen(index.Arguments);
                methode.EmitWithMethodRef(OpCode.CallVirt, objektKlasse, "get_Item", paramNamen);
                return;
            }

            if (knoten is InvokeExpression)
            {
                InvokeExpression invoke = (InvokeExpression)knoten;
                for (int i = 0; i < invoke.Arguments.Length; i++)
                {
                    Emit(invoke.Arguments[i], methode, parameter);
                }
                Emit(invoke.Target, methode, parameter);
                methode.Emit(OpCode.CallDelegate);
                return;
            }

            if (knoten is CallExpression)
            {
                CallExpression call = (CallExpression)knoten;
                if (call.Target != null)
                {
                    Emit(call.Target, methode, parameter);
                }
                for (int i = 0; i < call.Arguments.Length; i++)
                {
                    Emit(call.Arguments[i], methode, parameter);
                }
                string[] paramNamen = ArgumentTypNamen(call.Arguments);
                methode.EmitWithMethodRef(call.Target != null ? OpCode.CallVirt : OpCode.Call,
                    call.DeclaringTypeName, call.MethodName, paramNamen);
                return;
            }

            if (knoten is NewExpression)
            {
                NewExpression neu = (NewExpression)knoten;
                for (int i = 0; i < neu.Arguments.Length; i++)
                {
                    Emit(neu.Arguments[i], methode, parameter);
                }
                string[] paramNamen = ArgumentTypNamen(neu.Arguments);
                methode.EmitWithMethodRef(OpCode.NewObj, neu.TypeName, ".ctor", paramNamen);
                return;
            }

            if (knoten is NewArrayExpression)
            {
                NewArrayExpression array = (NewArrayExpression)knoten;
                if (array.Size != null)
                {
                    Emit(array.Size, methode, parameter);
                    methode.EmitWithTypeRef(OpCode.NewArr, array.ElementTypeName);
                }
                else
                {
                    methode.EmitWithI4(OpCode.LdcI4, array.Initializers.Length);
                    methode.EmitWithTypeRef(OpCode.NewArr, array.ElementTypeName);
                    for (int i = 0; i < array.Initializers.Length; i++)
                    {
                        methode.Emit(OpCode.Dup);
                        methode.EmitWithI4(OpCode.LdcI4, i);
                        Emit(array.Initializers[i], methode, parameter);
                        methode.Emit(OpCode.StElem);
                    }
                }
                return;
            }

            if (knoten is ConstantExpression)
            {
                ConstantExpression konstant = (ConstantExpression)knoten;
                EmitWertLiteral(konstant.Value, methode);
                return;
            }

            if (knoten is ParameterExpression)
            {
                ParameterExpression parameterKnoten = (ParameterExpression)knoten;
                // Identität: derselbe Parameter-Knoten ist im Baum verlinkt.
                int index = -1;
                for (int i = 0; i < parameter.Length; i++)
                {
                    if (parameter[i] == parameterKnoten) { index = i; break; }
                }
                if (index < 0)
                {
                    throw new InvalidOperationException("Compile(): Parameter-Knoten ohne Zuordnung.");
                }
                methode.EmitWithU16(OpCode.LdArg, index + 1); // this = Slot 0
                return;
            }

            throw new InvalidOperationException(
                "Compile(): Dieser Knoten-Typ wird in Ausdrucksbäumen nicht unterstützt (" + knoten.NodeType + ").");
        }

        /// <summary>Wert-Literale: je nach Typ der passende Ldc-Opcode. Objekt-Werte
        /// sind die Display-Instanz (this des generierten Codes).</summary>
        private static void EmitWertLiteral(object wert, DynamicMethod methode)
        {
            if (wert == null)
            {
                methode.Emit(OpCode.LdcNull);
                return;
            }
            if (wert is byte)
            {
                methode.EmitWithI4(OpCode.LdcI4, (int)(byte)wert);
                return;
            }
            if (wert is int)
            {
                methode.EmitWithI4(OpCode.LdcI4, (int)wert);
                return;
            }
            if (wert is long)
            {
                methode.EmitWithI8(OpCode.LdcI8, (long)wert);
                return;
            }
            if (wert is double)
            {
                methode.EmitWithR8(OpCode.LdcR8, (double)wert);
                return;
            }
            if (wert is bool)
            {
                methode.Emit((bool)wert ? OpCode.LdcTrue : OpCode.LdcFalse);
                return;
            }
            if (wert is char)
            {
                methode.EmitWithU16(OpCode.LdcChar, (int)(char)wert);
                return;
            }
            if (wert is string)
            {
                methode.EmitWithString(OpCode.LdcStr, (string)wert);
                return;
            }
            // Objekt-Wert: die Display-Instanz (this des generierten Codes).
            methode.EmitWithU16(OpCode.LdArg, 0);
        }

        private static string[] ArgumentTypNamen(Expression[] argumente)
        {
            string[] namen = new string[argumente.Length];
            for (int i = 0; i < argumente.Length; i++)
            {
                namen[i] = argumente[i].TypeName;
            }
            return namen;
        }

        private static OpCode BinaryOpCode(ExpressionType typ)
        {
            if (typ == ExpressionType.Add) { return OpCode.Add; }
            if (typ == ExpressionType.Subtract) { return OpCode.Sub; }
            if (typ == ExpressionType.Multiply) { return OpCode.Mul; }
            if (typ == ExpressionType.Divide) { return OpCode.Div; }
            if (typ == ExpressionType.Modulo) { return OpCode.Mod; }
            if (typ == ExpressionType.Equal) { return OpCode.Eq; }
            if (typ == ExpressionType.NotEqual) { return OpCode.Ne; }
            if (typ == ExpressionType.LessThan) { return OpCode.Lt; }
            if (typ == ExpressionType.GreaterThan) { return OpCode.Gt; }
            if (typ == ExpressionType.LessThanOrEqual) { return OpCode.Le; }
            if (typ == ExpressionType.GreaterThanOrEqual) { return OpCode.Ge; }
            if (typ == ExpressionType.Shl) { return OpCode.Shl; }
            if (typ == ExpressionType.Shr) { return OpCode.Shr; }
            if (typ == ExpressionType.BitAnd) { return OpCode.And; }
            if (typ == ExpressionType.BitOr) { return OpCode.Or; }
            if (typ == ExpressionType.BitXor) { return OpCode.Xor; }
            throw new InvalidOperationException("Compile(): Unbekannter Binär-Knoten " + typ + ".");
        }

        /// <summary>Die Display-Instanz: erste Constant mit einer __Closure_-Instanz
        /// als Wert (das Closure-Objekt des Lambda-Kontexts).</summary>
        private static object FindeDisplayInstanz(Expression knoten)
        {
            if (knoten is ConstantExpression)
            {
                ConstantExpression konstant = (ConstantExpression)knoten;
                if (konstant.Value != null && konstant.Value.GetType().Name.Contains("__Closure_"))
                {
                    return konstant.Value;
                }
                return null;
            }
            if (knoten is BinaryExpression)
            {
                BinaryExpression bin = (BinaryExpression)knoten;
                object gefunden = FindeDisplayInstanz(bin.Left);
                if (gefunden != null) { return gefunden; }
                return FindeDisplayInstanz(bin.Right);
            }
            if (knoten is UnaryExpression)
            {
                return FindeDisplayInstanz(((UnaryExpression)knoten).Operand);
            }
            if (knoten is ConditionalExpression)
            {
                ConditionalExpression cond = (ConditionalExpression)knoten;
                object gefunden = FindeDisplayInstanz(cond.Test);
                if (gefunden != null) { return gefunden; }
                gefunden = FindeDisplayInstanz(cond.IfTrue);
                if (gefunden != null) { return gefunden; }
                return FindeDisplayInstanz(cond.IfFalse);
            }
            if (knoten is MemberExpression)
            {
                MemberExpression member = (MemberExpression)knoten;
                if (member.Target != null) { return FindeDisplayInstanz(member.Target); }
                return null;
            }
            if (knoten is CallExpression)
            {
                CallExpression call = (CallExpression)knoten;
                if (call.Target != null)
                {
                    object gefunden = FindeDisplayInstanz(call.Target);
                    if (gefunden != null) { return gefunden; }
                }
                for (int i = 0; i < call.Arguments.Length; i++)
                {
                    object gefunden = FindeDisplayInstanz(call.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (knoten is InvokeExpression)
            {
                InvokeExpression invoke = (InvokeExpression)knoten;
                object gefunden = FindeDisplayInstanz(invoke.Target);
                if (gefunden != null) { return gefunden; }
                for (int i = 0; i < invoke.Arguments.Length; i++)
                {
                    gefunden = FindeDisplayInstanz(invoke.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (knoten is IndexExpression)
            {
                IndexExpression index = (IndexExpression)knoten;
                object gefunden = FindeDisplayInstanz(index.Object);
                if (gefunden != null) { return gefunden; }
                for (int i = 0; i < index.Arguments.Length; i++)
                {
                    gefunden = FindeDisplayInstanz(index.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (knoten is NewExpression)
            {
                NewExpression neu = (NewExpression)knoten;
                for (int i = 0; i < neu.Arguments.Length; i++)
                {
                    object gefunden = FindeDisplayInstanz(neu.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (knoten is NewArrayExpression)
            {
                NewArrayExpression array = (NewArrayExpression)knoten;
                if (array.Size != null)
                {
                    object gefunden = FindeDisplayInstanz(array.Size);
                    if (gefunden != null) { return gefunden; }
                }
                if (array.Initializers != null)
                {
                    for (int i = 0; i < array.Initializers.Length; i++)
                    {
                        object gefunden = FindeDisplayInstanz(array.Initializers[i]);
                        if (gefunden != null) { return gefunden; }
                    }
                }
                return null;
            }
            if (knoten is TypeBinaryExpression)
            {
                return FindeDisplayInstanz(((TypeBinaryExpression)knoten).Operand);
            }
            if (knoten is LambdaExpression)
            {
                LambdaExpression lam = (LambdaExpression)knoten;
                object gefunden = FindeDisplayInstanz(lam.Body);
                if (gefunden != null) { return gefunden; }
                for (int i = 0; i < lam.Parameters.Length; i++)
                {
                    gefunden = FindeDisplayInstanz(lam.Parameters[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            return null;
        }
    }
}
