// Der typisierte Lambda-Wrapper: "Expression<Func<int, bool>>" — der
// Compiler erkennt diesen Typ als Ziel für den Baum-Aufbau. Der
// Typparameter ist der Delegattyp (Func<…>/Action<…>), der die Signatur
// vorgibt. Instanzen sind LambdaExpressions.
namespace System.Linq.Expressions
{
    public class Expression<T> : LambdaExpression
    {
        public Expression(ParameterExpression[] parameters, Expression body,
            ExpressionType nodeType, string typeName)
            : base(parameters, body, nodeType, typeName)
        {
        }

        /// <summary>
        /// Kompiliert den Baum in einen aufrufbaren Delegaten. Die BCL
        /// walkt die Knoten und emittiert über System.Reflection.Emit
        /// HCS-Bytecode (einmalig); der Delegat läuft danach mit voller
        /// VM-Performance.
        /// </summary>
        public T Compile()
        {
            return RuntimeTreeCompiler.Compile<T>(this);
        }
    }
}
