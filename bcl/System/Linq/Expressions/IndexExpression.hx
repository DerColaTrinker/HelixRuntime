// Index-Knoten: Indexer-Zugriff ("liste[i]", "map[key]").
namespace System.Linq.Expressions
{
    public class IndexExpression : Expression
    {
        private Expression obj;
        private Expression[] arguments;

        public IndexExpression(Expression obj, Expression[] arguments,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.obj = obj;
            this.arguments = arguments;
        }

        /// Das indizierte Objekt.
        public Expression Object
        {
            get { return this.obj; }
        }

        public Expression[] Arguments
        {
            get { return this.arguments; }
        }
    }
}
