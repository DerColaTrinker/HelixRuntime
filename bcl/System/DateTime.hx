// Repräsentiert einen Zeitpunkt (Datum + Uhrzeit).
// Intern als long (Ticks seit 0001-01-01). Nicht veränderbar (immutable).
namespace System
{
    public struct DateTime
    {
        private long ticks;

        public DateTime(long ticks)
        {
            this.ticks = ticks;
        }

        // Aktuelle Zeit (aus der Systemuhr, via Intrinsic).
        private static extern long GetNowTicks();

        // Formatiert Ticks als Text (via Intrinsic).
        private static extern string FormatTicks(long ticks, string format);

        public static DateTime Now()
        {
            return new DateTime(GetNowTicks());
        }

        public override string ToString()
        {
            return FormatTicks(this.ticks, "yyyy-MM-dd HH:mm:ss");
        }

        public string ToDateString()
        {
            return FormatTicks(this.ticks, "yyyy-MM-dd");
        }

        public string ToTimeString()
        {
            return FormatTicks(this.ticks, "HH:mm:ss");
        }
    }
}
