// Brückenklasse für das primitive "long" (64-Bit-Ganzzahl).
namespace System
{
    public class Int64 : ValueType
    {
        public override extern string ToString();

        public static extern long Parse(string text);
    }
}
