// Parameter-Knoten: repräsentiert einen Lambda-Parameter im Baum. Die
// Instanz ist identitätsstabil — jede Nutzung desselben Parameters im
// Körper verweist auf dasselbe Knoten-Objekt.
namespace System.Linq.Expressions
{
    public class ParameterExpression : Expression
    {
        private string name;

        public ParameterExpression(string name, ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.name = name;
        }

        /// Der Name des Parameters (wie im Lambda geschrieben).
        public string Name
        {
            get { return this.name; }
        }
    }
}
