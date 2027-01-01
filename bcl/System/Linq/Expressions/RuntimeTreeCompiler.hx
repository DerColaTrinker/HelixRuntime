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
        public static T Compile<T>(Expression<T> tree)
        {
            object display = FindeDisplayInstanz(tree);

            ParameterExpression[] parameter = tree.Parameters;
            string[] paramTypeNames = new string[parameter.Length];
            for (int i = 0; i < parameter.Length; i++)
            {
                paramTypeNames[i] = parameter[i].TypeName;
            }

            DynamicMethod method = new DynamicMethod("CompileInvoke", tree.Body.TypeName, paramTypeNames);
            Emit(tree.Body, method, parameter);
            method.Emit(OpCode.Ret);
            return (T)method.CreateDelegate(tree.TypeName, display);
        }

        private static void Emit(Expression node, DynamicMethod method, ParameterExpression[] parameter)
        {
            if (node is BinaryExpression)
            {
                BinaryExpression bin = (BinaryExpression)node;
                if (bin.NodeType == ExpressionType.AndAlso || bin.NodeType == ExpressionType.OrElse)
                {
                    // Kurzschluss: linker Wert bleibt liegen, rechter nur bei Bedarf.
                    int endLabel = method.NewLabel();
                    Emit(bin.Left, method, parameter);
                    method.Emit(OpCode.Dup);
                    method.EmitBranch(bin.NodeType == ExpressionType.AndAlso ? OpCode.BrFalse : OpCode.BrTrue, endLabel);
                    method.Emit(OpCode.Pop);
                    Emit(bin.Right, method, parameter);
                    method.MarkLabel(endLabel);
                    return;
                }
                Emit(bin.Left, method, parameter);
                Emit(bin.Right, method, parameter);
                method.Emit(BinaryOpCode(bin.NodeType));
                return;
            }

            if (node is UnaryExpression)
            {
                UnaryExpression un = (UnaryExpression)node;
                Emit(un.Operand, method, parameter);
                if (un.NodeType == ExpressionType.Not)
                {
                    // bool-Negation über Sprung-Tanz (die VM-Not ist bitweise).
                    int trueLabel = method.NewLabel();
                    int endLabel = method.NewLabel();
                    method.EmitBranch(OpCode.BrTrue, trueLabel);
                    method.Emit(OpCode.LdcTrue);
                    method.EmitBranch(OpCode.Br, endLabel);
                    method.MarkLabel(trueLabel);
                    method.Emit(OpCode.LdcFalse);
                    method.MarkLabel(endLabel);
                }
                else if (un.NodeType == ExpressionType.Negate)
                {
                    method.Emit(OpCode.Neg);
                }
                else
                {
                    method.EmitWithTypeRef(OpCode.CastClass, un.TypeName);
                }
                return;
            }

            if (node is ConditionalExpression)
            {
                ConditionalExpression cond = (ConditionalExpression)node;
                Emit(cond.Test, method, parameter);
                int elseLabel = method.NewLabel();
                int endLabel = method.NewLabel();
                method.EmitBranch(OpCode.BrFalse, elseLabel);
                Emit(cond.IfTrue, method, parameter);
                method.EmitBranch(OpCode.Br, endLabel);
                method.MarkLabel(elseLabel);
                Emit(cond.IfFalse, method, parameter);
                method.MarkLabel(endLabel);
                return;
            }

            if (node is MemberExpression)
            {
                MemberExpression member = (MemberExpression)node;
                if (member.Target == null)
                {
                    throw new InvalidOperationException(
                        "Compile(): Statische Member-Ausdrücke werden in Bäumen nicht unterstützt.");
                }
                Emit(member.Target, method, parameter);
                method.EmitWithFieldRef(OpCode.LdFld, member.Target.TypeName, member.MemberName);
                return;
            }

            if (node is TypeBinaryExpression)
            {
                TypeBinaryExpression typBin = (TypeBinaryExpression)node;
                Emit(typBin.Operand, method, parameter);
                method.EmitWithTypeRef(OpCode.IsInst, typBin.CheckTypeName);
                return;
            }

            if (node is IndexExpression)
            {
                IndexExpression index = (IndexExpression)node;
                Emit(index.Object, method, parameter);
                for (int i = 0; i < index.Arguments.Length; i++)
                {
                    Emit(index.Arguments[i], method, parameter);
                }
                string objectClass = index.Object.TypeName;
                string[] paramNamen = argumentTypeNames(index.Arguments);
                method.EmitWithMethodRef(OpCode.CallVirt, objectClass, "get_Item", paramNamen);
                return;
            }

            if (node is InvokeExpression)
            {
                InvokeExpression invoke = (InvokeExpression)node;
                for (int i = 0; i < invoke.Arguments.Length; i++)
                {
                    Emit(invoke.Arguments[i], method, parameter);
                }
                Emit(invoke.Target, method, parameter);
                method.Emit(OpCode.CallDelegate);
                return;
            }

            if (node is CallExpression)
            {
                CallExpression call = (CallExpression)node;
                if (call.Target != null)
                {
                    Emit(call.Target, method, parameter);
                }
                for (int i = 0; i < call.Arguments.Length; i++)
                {
                    Emit(call.Arguments[i], method, parameter);
                }
                string[] paramNamen = argumentTypeNames(call.Arguments);
                method.EmitWithMethodRef(call.Target != null ? OpCode.CallVirt : OpCode.Call,
                    call.DeclaringTypeName, call.MethodName, paramNamen);
                return;
            }

            if (node is NewExpression)
            {
                NewExpression newBuffer = (NewExpression)node;
                for (int i = 0; i < newBuffer.Arguments.Length; i++)
                {
                    Emit(newBuffer.Arguments[i], method, parameter);
                }
                string[] paramNamen = argumentTypeNames(newBuffer.Arguments);
                method.EmitWithMethodRef(OpCode.NewObj, newBuffer.TypeName, ".ctor", paramNamen);
                return;
            }

            if (node is NewArrayExpression)
            {
                NewArrayExpression array = (NewArrayExpression)node;
                if (array.Size != null)
                {
                    Emit(array.Size, method, parameter);
                    method.EmitWithTypeRef(OpCode.NewArr, array.ElementTypeName);
                }
                else
                {
                    method.EmitWithI4(OpCode.LdcI4, array.Initializers.Length);
                    method.EmitWithTypeRef(OpCode.NewArr, array.ElementTypeName);
                    for (int i = 0; i < array.Initializers.Length; i++)
                    {
                        method.Emit(OpCode.Dup);
                        method.EmitWithI4(OpCode.LdcI4, i);
                        Emit(array.Initializers[i], method, parameter);
                        method.Emit(OpCode.StElem);
                    }
                }
                return;
            }

            if (node is ConstantExpression)
            {
                ConstantExpression konstant = (ConstantExpression)node;
                EmitWertLiteral(konstant.Value, method);
                return;
            }

            if (node is ParameterExpression)
            {
                ParameterExpression parameterNode = (ParameterExpression)node;
                // Identität: derselbe Parameter-Knoten ist im Baum verlinkt.
                int index = -1;
                for (int i = 0; i < parameter.Length; i++)
                {
                    if (parameter[i] == parameterNode) { index = i; break; }
                }
                if (index < 0)
                {
                    throw new InvalidOperationException("Compile(): Parameter-Knoten ohne Zuordnung.");
                }
                method.EmitWithU16(OpCode.LdArg, index + 1); // this = Slot 0
                return;
            }

            throw new InvalidOperationException(
                "Compile(): Dieser Knoten-Typ wird in Ausdrucksbäumen nicht unterstützt (" + node.NodeType + ").");
        }

        /// <summary>Wert-Literale: je nach Typ der passende Ldc-Opcode. Objekt-Werte
        /// sind die Display-Instanz (this des generierten Codes).</summary>
        private static void EmitWertLiteral(object value, DynamicMethod method)
        {
            if (value == null)
            {
                method.Emit(OpCode.LdcNull);
                return;
            }
            if (value is byte)
            {
                method.EmitWithI4(OpCode.LdcI4, (int)(byte)value);
                return;
            }
            if (value is int)
            {
                method.EmitWithI4(OpCode.LdcI4, (int)value);
                return;
            }
            if (value is long)
            {
                method.EmitWithI8(OpCode.LdcI8, (long)value);
                return;
            }
            if (value is double)
            {
                method.EmitWithR8(OpCode.LdcR8, (double)value);
                return;
            }
            if (value is bool)
            {
                method.Emit((bool)value ? OpCode.LdcTrue : OpCode.LdcFalse);
                return;
            }
            if (value is char)
            {
                method.EmitWithU16(OpCode.LdcChar, (int)(char)value);
                return;
            }
            if (value is string)
            {
                method.EmitWithString(OpCode.LdcStr, (string)value);
                return;
            }
            // Objekt-Wert: die Display-Instanz (this des generierten Codes).
            method.EmitWithU16(OpCode.LdArg, 0);
        }

        private static string[] argumentTypeNames(Expression[] arguments)
        {
            string[] names = new string[arguments.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                names[i] = arguments[i].TypeName;
            }
            return names;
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
        private static object FindeDisplayInstanz(Expression node)
        {
            if (node is ConstantExpression)
            {
                ConstantExpression konstant = (ConstantExpression)node;
                if (konstant.Value != null && konstant.Value.GetType().Name.Contains("__Closure_"))
                {
                    return konstant.Value;
                }
                return null;
            }
            if (node is BinaryExpression)
            {
                BinaryExpression bin = (BinaryExpression)node;
                object gefunden = FindeDisplayInstanz(bin.Left);
                if (gefunden != null) { return gefunden; }
                return FindeDisplayInstanz(bin.Right);
            }
            if (node is UnaryExpression)
            {
                return FindeDisplayInstanz(((UnaryExpression)node).Operand);
            }
            if (node is ConditionalExpression)
            {
                ConditionalExpression cond = (ConditionalExpression)node;
                object gefunden = FindeDisplayInstanz(cond.Test);
                if (gefunden != null) { return gefunden; }
                gefunden = FindeDisplayInstanz(cond.IfTrue);
                if (gefunden != null) { return gefunden; }
                return FindeDisplayInstanz(cond.IfFalse);
            }
            if (node is MemberExpression)
            {
                MemberExpression member = (MemberExpression)node;
                if (member.Target != null) { return FindeDisplayInstanz(member.Target); }
                return null;
            }
            if (node is CallExpression)
            {
                CallExpression call = (CallExpression)node;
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
            if (node is InvokeExpression)
            {
                InvokeExpression invoke = (InvokeExpression)node;
                object gefunden = FindeDisplayInstanz(invoke.Target);
                if (gefunden != null) { return gefunden; }
                for (int i = 0; i < invoke.Arguments.Length; i++)
                {
                    gefunden = FindeDisplayInstanz(invoke.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (node is IndexExpression)
            {
                IndexExpression index = (IndexExpression)node;
                object gefunden = FindeDisplayInstanz(index.Object);
                if (gefunden != null) { return gefunden; }
                for (int i = 0; i < index.Arguments.Length; i++)
                {
                    gefunden = FindeDisplayInstanz(index.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (node is NewExpression)
            {
                NewExpression newBuffer = (NewExpression)node;
                for (int i = 0; i < newBuffer.Arguments.Length; i++)
                {
                    object gefunden = FindeDisplayInstanz(newBuffer.Arguments[i]);
                    if (gefunden != null) { return gefunden; }
                }
                return null;
            }
            if (node is NewArrayExpression)
            {
                NewArrayExpression array = (NewArrayExpression)node;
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
            if (node is TypeBinaryExpression)
            {
                return FindeDisplayInstanz(((TypeBinaryExpression)node).Operand);
            }
            if (node is LambdaExpression)
            {
                LambdaExpression lam = (LambdaExpression)node;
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
