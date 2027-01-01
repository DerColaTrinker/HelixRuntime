// Eine Zeitspanne (Dauer) — intern als Ticks (100-Nanosecond-Einheiten,
// wie in .NET). Ensteht z. B. aus DateTime.Bis(...) oder den From*-Fabriken
// und unterstützt Arithmetik mit Operatoren:
//
//   TimeSpan dauer = DateTime.Now().Bis(später);
//   TimeSpan verdoppelt = dauer + dauer;
//   Console.WriteLine(dauer.TotalSeconds);
namespace System
{
    public struct TimeSpan
    {
        private long ticks;

        public TimeSpan(long ticks)
        {
            this.ticks = ticks;
        }

        // ---- Fabriken ----------------------------------------------------

        public static TimeSpan FromDays(double tage) { return new TimeSpan((long)(tage * 864000000000L)); }
        public static TimeSpan FromHours(double stunden) { return new TimeSpan((long)(stunden * 36000000000L)); }
        public static TimeSpan FromMinutes(double minuten) { return new TimeSpan((long)(minuten * 600000000L)); }
        public static TimeSpan FromSeconds(double sekunden) { return new TimeSpan((long)(sekunden * 10000000L)); }
        public static TimeSpan FromMilliseconds(double millisekunden) { return new TimeSpan((long)(millisekunden * 10000L)); }

        /// Zeitspanne zwischen zwei Zeitpunkten (später - früher = positiv).
        public static TimeSpan Zwischen(DateTime von, DateTime bis)
        {
            return new TimeSpan(bis.Ticks() - von.Ticks());
        }

        // ---- Gesamt-Werte (double, können bruchteile enthalten) ----------

        public double TotalDays { get { return this.ticks / 864000000000.0; } }
        public double TotalHours { get { return this.ticks / 36000000000.0; } }
        public double TotalMinutes { get { return this.ticks / 600000000.0; } }
        public double TotalSeconds { get { return this.ticks / 10000000.0; } }
        public double TotalMilliseconds { get { return this.ticks / 10000.0; } }

        // ---- Bestandteile (int, wie in .NET) -----------------------------

        public int Days { get { return (int)(this.ticks / 864000000000L); } }
        public int Hours { get { return (int)(this.ticks / 36000000000L % 24L); } }
        public int Minutes { get { return (int)(this.ticks / 600000000L % 60L); } }
        public int Seconds { get { return (int)(this.ticks / 10000000L % 60L); } }
        public int Milliseconds { get { return (int)(this.ticks / 10000L % 1000L); } }

        /// Format "t.hh:mm:ss" (Tage nur wenn vorhanden, wie in .NET).
        public override string ToString()
        {
            long sekundenGesamt = this.ticks / 10000000L;
            if (sekundenGesamt < 0) { sekundenGesamt = -sekundenGesamt; }
            long tage = sekundenGesamt / 86400L;
            long stunden = sekundenGesamt / 3600L % 24L;
            long minuten = sekundenGesamt / 60L % 60L;
            long sekunden = sekundenGesamt % 60L;

            string text = "";
            if (tage > 0) { text = tage + "."; }
            return text + Zwei((int)stunden) + ":" + Zwei((int)minuten) + ":" + Zwei((int)sekunden);
        }

        private static string Zwei(int wert)
        {
            if (wert < 10) { return "0" + wert; }
            return "" + wert;
        }

        // ---- Operatoren ---------------------------------------------------

        public static TimeSpan operator +(TimeSpan a, TimeSpan b) { return new TimeSpan(a.ticks + b.ticks); }
        public static TimeSpan operator -(TimeSpan a, TimeSpan b) { return new TimeSpan(a.ticks - b.ticks); }
        public static TimeSpan operator *(TimeSpan a, double faktor) { return new TimeSpan((long)(a.ticks * faktor)); }
        public static TimeSpan operator /(TimeSpan a, double faktor) { return new TimeSpan((long)(a.ticks / faktor)); }
        public static double operator /(TimeSpan a, TimeSpan b) { return (double)a.ticks / (double)b.ticks; }
        public static bool operator ==(TimeSpan a, TimeSpan b) { return a.ticks == b.ticks; }
        public static bool operator !=(TimeSpan a, TimeSpan b) { return !(a == b); }
        public static bool operator <(TimeSpan a, TimeSpan b) { return a.ticks < b.ticks; }
        public static bool operator >(TimeSpan a, TimeSpan b) { return a.ticks > b.ticks; }
        public static bool operator <=(TimeSpan a, TimeSpan b) { return a.ticks <= b.ticks; }
        public static bool operator >=(TimeSpan a, TimeSpan b) { return a.ticks >= b.ticks; }
    }
}
