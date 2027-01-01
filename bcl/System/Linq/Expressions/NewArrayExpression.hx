// Array-Erzeugungs-Knoten: entweder mit Größe ("new int[5]") oder mit
// Initializer ("new int[] { 1, 2, 3 }") — genau eines der beiden Felder
// ist gesetzt.
namespace System.Linq.Expressions
{
    public class NewArrayExpression : Expression
    {
        private string elementTypeName;
        private Expression size;
        private Expression[] initializers;

        public NewArrayExpression(string elementTypeName, Expression size, Expression[] initializers,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.elementTypeName = elementTypeName;
            this.size = size;
            this.initializers = initializers;
        }

        /// Der Elementtyp ("int", "System.String", …).
        public string ElementTypeName
        {
            get { return this.elementTypeName; }
        }

        /// Die Größen-Angabe (null bei Initializer-Form).
        public Expression Size
        {
            get { return this.size; }
        }

        /// Die Initializer-Ausdrücke (null bei Größen-Form).
        public Expression[] Initializers
        {
            get { return this.initializers; }
        }
    }
}
