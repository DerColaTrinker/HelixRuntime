// Zufallszahlen über die Runtime (gesamter Zustand wird von .NET verwaltet).
// Die drei Next-Varianten haben eigene Namen, da die Intrinsics-Registry
// der Runtime nur einen Eintrag pro Name hat.
namespace System
{
    public class Random
    {
        // Liefert eine nicht-negative Zufallszahl (0 bis int.MaxValue).
        public static extern int Next();

        // Liefert eine Zufallszahl von 0 (inklusive) bis max (exklusiv).
        public static extern int NextMax(int max);

        // Liefert eine Zufallszahl von min (inklusive) bis max (exklusiv).
        public static extern int NextRange(int min, int max);

        // Liefert eine Zufallszahl von 0.0 bis 1.0.
        public static extern double NextDouble();
    }
}
