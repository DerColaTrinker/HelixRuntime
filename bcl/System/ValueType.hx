// Die Basisklasse aller Wertetypen (int, double, char, bool, enum).
// Wertetypen werden bei Zuweisung KOPIIERT und können nicht null sein.
// Die Brückenklassen (Int32, Double, Boolean, Char) und System.Enum
// erben von ValueType.
namespace System
{
    public class ValueType
    {
        public override string ToString()
        {
            return this.GetType().Name;
        }

        public override bool Equals(object other)
        {
            return this == other;
        }
    }
}
