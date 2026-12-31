// Zugriff auf den Garbage Collector. Collect() erzwingt eine vollständige
// Mark-and-Sweep-Runde – praktisch zum Experimentieren und Lernen.
namespace System
{
    public static class GC
    {
        public static extern void Collect();
    }
}
