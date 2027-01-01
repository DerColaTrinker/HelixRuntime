// Ternär-Knoten: die Bedingungsauswertung "bedingung ? a : b".
namespace System.Linq.Expressions
{
    public class ConditionalExpression : Expression
    {
        private Expression condition;
        private Expression ifTrue;
        private Expression ifFalse;

        public ConditionalExpression(Expression condition, Expression ifTrue, Expression ifFalse,
            ExpressionType nodeType, string typeName)
            : base(nodeType, typeName)
        {
            this.condition = condition;
            this.ifTrue = ifTrue;
            this.ifFalse = ifFalse;
        }

        /// Die Bedingung.
        public Expression Test
        {
            get { return this.condition; }
        }

        public Expression IfTrue
        {
            get { return this.ifTrue; }
        }

        public Expression IfFalse
        {
            get { return this.ifFalse; }
        }
    }
}
