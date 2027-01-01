// Index-Knoten: Indexer-Zugriff ("liste[i]", "map[key]").
namespace System.Linq.Expressions
{
    public class IndexExpression : Expression
    {
        private Expression objekt;
        private Expression[] arguments;

        public IndexExpression(Expression objekt, Expression[] arguments,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.objekt = objekt;
            this.arguments = arguments;
        }

        /// Das indizierte Objekt.
        public Expression Object
        {
            get { return this.objekt; }
        }

        public Expression[] Arguments
        {
            get { return this.arguments; }
        }
    }
}
