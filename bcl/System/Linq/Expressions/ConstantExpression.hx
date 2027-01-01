// Konstanten-Knoten: ein zur Bau-Zeit feststehender Wert. Auch Objekte
// (etwa die Display-Instanz bei erfassten Variablen) kommen als Konstante
// in den Baum.
namespace System.Linq.Expressions
{
    public class ConstantExpression : Expression
    {
        private object value;

        public ConstantExpression(object value, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.value = value;
        }

        /// Der Wert (typgelöscht — int, string, Objektreferenz, …).
        public object Value
        {
            get { return this.value; }
        }
    }
}
