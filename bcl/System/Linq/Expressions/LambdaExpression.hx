// Lambda-Knoten: Parameter + Körper als Baum (auch verschachtelt). Das
// Wurzel-Objekt eines Expression<T>-Baums ist eine Expression<T> — eine
// Unterklasse, die denselben Aufbau trägt.
namespace System.Linq.Expressions
{
    public class LambdaExpression : Expression
    {
        private ParameterExpression[] parameters;
        private Expression body;

        public LambdaExpression(ParameterExpression[] parameters, Expression body,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.parameters = parameters;
            this.body = body;
        }

        /// Die Parameter-Knoten (identitätsstabil mit den Body-Verweisen).
        public ParameterExpression[] Parameters
        {
            get { return this.parameters; }
        }

        public Expression Body
        {
            get { return this.body; }
        }
    }
}
