// Mathematische Hilfsfunktionen.
// Die Ganzzahl-Varianten (Abs, Min, Max für int) sind in HCS implementiert.
// Die Gleitkomma-Funktionen: Floor/Ceiling/Round/Abs sind HCS,
// Sqrt und Pow brauchen echte IEEE-Mathematik (Intrinsics).
namespace System
{
    public static class Math
    {
        public static int Abs(int value)
        {
            return value < 0 ? -value : value;
        }

        public static int Min(int a, int b)
        {
            return a < b ? a : b;
        }

        public static int Max(int a, int b)
        {
            return a > b ? a : b;
        }

        public static double Abs(double value)
        {
            return value < 0 ? -value : value;
        }

        public static extern double Sqrt(double value);

        public static extern double Pow(double x, double y);

        public static double Floor(double value)
        {
            int ganz = (int)value;
            if (value < 0 && value != ganz)
            {
                return ganz - 1;
            }
            return ganz;
        }

        public static double Ceiling(double value)
        {
            return -Floor(-value);
        }

        public static double Round(double value)
        {
            return Floor(value + 0.5);
        }
    }
}
