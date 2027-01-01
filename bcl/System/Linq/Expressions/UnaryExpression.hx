// Unär-Knoten: Not (!), Negate (-) und Convert (explizite Casts — der
// Zieltyp steht in TypeName der Basisklasse).
namespace System.Linq.Expressions
{
    public class UnaryExpression : Expression
    {
        private Expression operand;

        public UnaryExpression(Expression operand, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.operand = operand;
        }

        public Expression Operand
        {
            get { return this.operand; }
        }
    }
}
