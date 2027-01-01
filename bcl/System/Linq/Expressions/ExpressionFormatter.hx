// Lesbare Darstellung eines Ausdrucksbaums (Debug-Ansicht, wie die
// DebugView-Texte in .NET). Reine HCS-Implementierung — läuft ohne
// Compiler-Unterstützung über die Knoten.
namespace System.Linq.Expressions
{
    public static class ExpressionFormatter
    {
        /// Formatiert einen Ausdrucksbaum lesbar ("(x) => ((x > 5) && (x < 100))").
        public static string Format(Expression e)
        {
            if (e is LambdaExpression)
            {
                LambdaExpression lam = (LambdaExpression)e;
                string parameter = "";
                for (int i = 0; i < lam.Parameters.Length; i++)
                {
                    if (i > 0) { parameter = parameter + ", "; }
                    parameter = parameter + lam.Parameters[i].Name;
                }
                return "(" + parameter + ") => " + Format(lam.Body);
            }
            if (e is BinaryExpression)
            {
                BinaryExpression bin = (BinaryExpression)e;
                return "(" + Format(bin.Left) + " " + OperatorText(bin.NodeType) + " " + Format(bin.Right) + ")";
            }
            if (e is ConditionalExpression)
            {
                ConditionalExpression cond = (ConditionalExpression)e;
                return "(" + Format(cond.Test) + " ? " + Format(cond.IfTrue) + " : " + Format(cond.IfFalse) + ")";
            }
            if (e is UnaryExpression)
            {
                UnaryExpression un = (UnaryExpression)e;
                if (un.NodeType == ExpressionType.Not) { return "!" + Format(un.Operand); }
                if (un.NodeType == ExpressionType.Negate) { return "-" + Format(un.Operand); }
                return "((" + Format(un.Operand) + ") as " + un.TypeName + ")";
            }
            if (e is TypeBinaryExpression)
            {
                TypeBinaryExpression typBin = (TypeBinaryExpression)e;
                return "(" + Format(typBin.Operand) + " is " + typBin.CheckTypeName + ")";
            }
            if (e is MemberExpression)
            {
                MemberExpression member = (MemberExpression)e;
                if (member.Target == null) { return member.MemberName; }
                return Format(member.Target) + "." + member.MemberName;
            }
            if (e is IndexExpression)
            {
                IndexExpression index = (IndexExpression)e;
                string argumente = ArgumenteText(index.Arguments);
                return Format(index.Object) + "[" + argumente + "]";
            }
            if (e is InvokeExpression)
            {
                InvokeExpression invoke = (InvokeExpression)e;
                return Format(invoke.Target) + "(" + ArgumenteText(invoke.Arguments) + ")";
            }
            if (e is CallExpression)
            {
                CallExpression call = (CallExpression)e;
                string ziel;
                if (call.Target == null)
                {
                    // Letzten Punkt suchen (String.LastIndexOf existiert nicht).
                    string voll = call.TypeName;
                    int punkt = -1;
                    for (int i = 0; i < voll.Length; i++)
                    {
                        if (voll[i] == '.') { punkt = i; }
                    }
                    ziel = voll.Substring(0, punkt);
                }
                else
                {
                    ziel = Format(call.Target);
                }
                string punktString = ".";
                string result = ziel + punktString + call.MethodName;
                result = result + "(" + ArgumenteText(call.Arguments) + ")";
                return result;
            }
            if (e is NewExpression)
            {
                NewExpression neu = (NewExpression)e;
                return "new " + neu.TypeName + "(" + ArgumenteText(neu.Arguments) + ")";
            }
            if (e is NewArrayExpression)
            {
                NewArrayExpression array = (NewArrayExpression)e;
                if (array.Size != null) { return "new " + array.ElementTypeName + "[" + Format(array.Size) + "]"; }
                return "new " + array.ElementTypeName + "[] { " + ArgumenteText(array.Initializers) + " }";
            }
            if (e is ParameterExpression)
            {
                return ((ParameterExpression)e).Name;
            }
            if (e is ConstantExpression)
            {
                ConstantExpression konstant = (ConstantExpression)e;
                if (konstant.Value == null) { return "null"; }
                return konstant.Value.ToString();
            }
            return "?";
        }

        private static string ArgumenteText(Expression[] argumente)
        {
            string text = "";
            for (int i = 0; i < argumente.Length; i++)
            {
                if (i > 0) { text = text + ", "; }
                text = text + Format(argumente[i]);
            }
            return text;
        }

        private static string OperatorText(ExpressionType typ)
        {
            if (typ == ExpressionType.Add) { return "+"; }
            if (typ == ExpressionType.Subtract) { return "-"; }
            if (typ == ExpressionType.Multiply) { return "*"; }
            if (typ == ExpressionType.Divide) { return "/"; }
            if (typ == ExpressionType.Modulo) { return "%"; }
            if (typ == ExpressionType.Equal) { return "=="; }
            if (typ == ExpressionType.NotEqual) { return "!="; }
            if (typ == ExpressionType.GreaterThan) { return ">"; }
            if (typ == ExpressionType.GreaterThanOrEqual) { return ">="; }
            if (typ == ExpressionType.LessThan) { return "<"; }
            if (typ == ExpressionType.LessThanOrEqual) { return "<="; }
            if (typ == ExpressionType.AndAlso) { return "&&"; }
            if (typ == ExpressionType.OrElse) { return "||"; }
            if (typ == ExpressionType.Shl) { return "<<"; }
            if (typ == ExpressionType.Shr) { return ">>"; }
            if (typ == ExpressionType.BitAnd) { return "&"; }
            if (typ == ExpressionType.BitOr) { return "|"; }
            if (typ == ExpressionType.BitXor) { return "^"; }
            return "?";
        }
    }
}
