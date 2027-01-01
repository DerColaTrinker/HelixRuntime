// Invoke-Knoten: Aufruf eines Delegat-Werts ("f(x)" — das Ziel ist die
// Delegat-Expression selbst, nicht eine Methode).
namespace System.Linq.Expressions
{
    public class InvokeExpression : Expression
    {
        private Expression target;
        private Expression[] arguments;

        public InvokeExpression(Expression target, Expression[] arguments,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.target = target;
            this.arguments = arguments;
        }

        public Expression Target
        {
            get { return this.target; }
        }

        public Expression[] Arguments
        {
            get { return this.arguments; }
        }
    }
}
