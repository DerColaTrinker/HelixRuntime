// Repräsentiert ein Datum (ohne Uhrzeit). Intern als long (Ticks).
namespace System
{
    public struct DateOnly
    {
        private long ticks;

        public DateOnly(long ticks)
        {
            this.ticks = ticks;
        }

        private static extern long GetNowTicks();

        private static extern string FormatTicks(long ticks, string format);

        public static DateOnly Now()
        {
            return new DateOnly(GetNowTicks());
        }

        public override string ToString()
        {
            return FormatTicks(this.ticks, "yyyy-MM-dd");
        }
    }
}
