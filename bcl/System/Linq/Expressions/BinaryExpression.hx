// Binär-Knoten: arithmetische, vergleichende, logische und bitweise
// Operationen mit zwei Operanden.
namespace System.Linq.Expressions
{
    public class BinaryExpression : Expression
    {
        private Expression left;
        private Expression right;

        public BinaryExpression(Expression left, Expression right, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.left = left;
            this.right = right;
        }

        public Expression Left
        {
            get { return this.left; }
        }

        public Expression Right
        {
            get { return this.right; }
        }
    }
}
