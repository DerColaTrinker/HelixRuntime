// Basisklasse aller Ausdrucksbaum-Knoten: Jeder Knoten kennt seine Art und
// seinen statischen Typ. Der Compiler baut diese Bäume, wenn ein Lambda an
// einen Expression<T>-Parameter oder eine Expression<T>-Variable gebunden
// wird — statt Bytecode entsteht ein inspizierbarer Datenbaum.
// Alle Knoten sind unveränderlich (immutable): Werte nur über den
// Konstruktor, lesbar über Properties.
namespace System.Linq.Expressions
{
    public class Expression
    {
        private ExpressionType nodeType;
        private string typeName;

        public Expression(ExpressionType nodeType, string typeName)
        {
            this.nodeType = nodeType;
            this.typeName = typeName;
        }

        /// Die Art des Knotens.
        public ExpressionType NodeType
        {
            get { return this.nodeType; }
        }

        /// Der statische Typ des Ausdrucks ("int", "System.String", …).
        public string TypeName
        {
            get { return this.typeName; }
        }
    }
}
