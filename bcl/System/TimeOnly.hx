// Repräsentiert eine Uhrzeit (ohne Datum). Intern als long (Ticks).
namespace System
{
    public struct TimeOnly
    {
        private long ticks;

        public TimeOnly(long ticks)
        {
            this.ticks = ticks;
        }

        private static extern long GetNowTicks();

        private static extern string FormatTicks(long ticks, string format);

        public static TimeOnly Now()
        {
            return new TimeOnly(GetNowTicks());
        }

        public override string ToString()
        {
            return FormatTicks(this.ticks, "HH:mm:ss");
        }
    }
}
