// Die Art eines Ausdrucksbaum-Knotens (analog System.Linq.Expressions.ExpressionType).
namespace System.Linq.Expressions
{
    public enum ExpressionType
    {
        Parameter, Constant, Not, Negate, Convert,
        Add, Subtract, Multiply, Divide, Modulo, Shl, Shr, BitAnd, BitOr, BitXor,
        Equal, NotEqual, GreaterThan, GreaterThanOrEqual, LessThan, LessThanOrEqual,
        AndAlso, OrElse,
        MemberAccess, Call, Invoke, Index, New, NewArray, TypeIs, Conditional, Lambda
    }
}
