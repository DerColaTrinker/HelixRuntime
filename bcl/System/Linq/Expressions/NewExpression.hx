// New-Knoten: Objekt-Erzeugung ("new Person("Anna", 31)").
namespace System.Linq.Expressions
{
    public class NewExpression : Expression
    {
        private Expression[] arguments;

        public NewExpression(Expression[] arguments, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.arguments = arguments;
        }

        public Expression[] Arguments
        {
            get { return this.arguments; }
        }
    }
}
