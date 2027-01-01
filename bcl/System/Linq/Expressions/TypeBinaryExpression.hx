// is-Prüfung-Knoten: "x is Person" — das Ergebnis ist bool, der geprüfte
// Zieltyp steht in CheckTypeName.
namespace System.Linq.Expressions
{
    public class TypeBinaryExpression : Expression
    {
        private Expression operand;
        private string checkTypeName;

        public TypeBinaryExpression(Expression operand, string checkTypeName,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.operand = operand;
            this.checkTypeName = checkTypeName;
        }

        public Expression Operand
        {
            get { return this.operand; }
        }

        /// Der geprüfte Ziel-Typ.
        public string CheckTypeName
        {
            get { return this.checkTypeName; }
        }
    }
}
