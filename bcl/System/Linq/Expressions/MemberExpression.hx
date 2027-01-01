// Member-Knoten: Feld- und Property-Zugriff. Das Target ist null bei
// statischen Membern; bei Instanz-Membern eine Unter-Expression (bei
// erfassten Variablen eine ConstantExpression der Display-Instanz —
// wie in .NET die ConstantExpression des Closure-Objekts).
namespace System.Linq.Expressions
{
    public class MemberExpression : Expression
    {
        private Expression target;
        private string memberName;

        public MemberExpression(Expression target, string memberName, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.target = target;
            this.memberName = memberName;
        }

        public Expression Target
        {
            get { return this.target; }
        }

        /// Der Name des Feldes bzw. der Property.
        public string MemberName
        {
            get { return this.memberName; }
        }
    }
}
