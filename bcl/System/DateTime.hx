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

        /// Die rohen Ticks (für TimeSpan-Arithmetik und Vergleiche).
        public long Ticks()
        {
            return this.ticks;
        }

        /// Neuer Zeitpunkt: this + Zeitspanne.
        public DateTime Plus(TimeSpan spanne)
        {
            return new DateTime(this.ticks + (long)(spanne.TotalMilliseconds * 10000.0));
        }

        /// Neuer Zeitpunkt: this - Zeitspanne.
        public DateTime Minus(TimeSpan spanne)
        {
            return new DateTime(this.ticks - (long)(spanne.TotalMilliseconds * 10000.0));
        }

        /// Zeitspanne zwischen this und dem anderen Zeitpunkt.
        public TimeSpan Bis(DateTime anderer)
        {
            return new TimeSpan(anderer.Ticks() - this.ticks);
        }

        // ---- Operatoren ---------------------------------------------------

        public static DateTime operator +(DateTime a, TimeSpan b) { return a.Plus(b); }
        public static DateTime operator -(DateTime a, TimeSpan b) { return a.Minus(b); }
        public static TimeSpan operator -(DateTime a, DateTime b) { return new TimeSpan(a.ticks - b.ticks); }
        public static bool operator ==(DateTime a, DateTime b) { return a.ticks == b.ticks; }
        public static bool operator !=(DateTime a, DateTime b) { return !(a == b); }
        public static bool operator <(DateTime a, DateTime b) { return a.ticks < b.ticks; }
        public static bool operator >(DateTime a, DateTime b) { return a.ticks > b.ticks; }
        public static bool operator <=(DateTime a, DateTime b) { return a.ticks <= b.ticks; }
        public static bool operator >=(DateTime a, DateTime b) { return a.ticks >= b.ticks; }
    }
}
