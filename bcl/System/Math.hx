// Mathematische Hilfsfunktionen.
// Die Ganzzahl-Varianten (Abs, Min, Max für int) sind in HCS implementiert;
// die Gleitkomma-Funktionen brauchen echte Mathematik und bleiben Intrinsics.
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

        public static extern double Abs(double value);

        public static extern double Sqrt(double value);

        public static extern double Pow(double x, double y);

        public static extern double Floor(double value);

        public static extern double Ceiling(double value);

        public static extern double Round(double value);
    }
}
