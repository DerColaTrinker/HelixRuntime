// Aufruf-Knoten: Methodenaufruf mit Ziel (null bei statischen Aufrufen),
// Methodennamen und Argument-Baum.
namespace System.Linq.Expressions
{
    public class CallExpression : Expression
    {
        private Expression target;
        private string methodName;
        private Expression[] arguments;

        public CallExpression(Expression target, string methodName, Expression[] arguments,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.target = target;
            this.methodName = methodName;
            this.arguments = arguments;
        }

        public Expression Target
        {
            get { return this.target; }
        }

        /// Der Name der aufgerufenen Methode.
        public string MethodName
        {
            get { return this.methodName; }
        }

        /// Die Argument-Ausdrücke.
        public Expression[] Arguments
        {
            get { return this.arguments; }
        }
    }
}
