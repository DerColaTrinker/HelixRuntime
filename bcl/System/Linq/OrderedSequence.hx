// Geordnete Sequenz: Ergebnis von OrderBy. ThenBy sortiert die bestehende
// Reihenfolge stabil nach einem weiteren Schlüssel — die bisherige Ordnung
// bleibt bei gleichem Schlüssel erhalten (ThenBy-Semantik wie in .NET).
// Der Sortierkern ist ein iterativer Bottom-Up-Merge-Sort (stabil).
namespace System.Linq
{
    /// <summary>
    /// Ergebnis von OrderBy — eine Sequenz mit fester Ordnung. Implementiert
    /// IEnumerable&lt;T&gt;, damit alle anderen Erweiterungen (Where, Count,
    /// First, …) direkt darauf arbeiten.
    /// </summary>
    public class OrderedSequence<T> : System.Collections.Generic.IEnumerable<T>
    {
        private T[] items;
        // Die kumulative Ordnung: vergleicht zwei Elemente nach ALLEN bisherigen
        // Schlüsseln. ThenBy hängt den neuen Schlüssel als TIEBREAK an — die
        // bisherige Reihenfolge bleibt primär (Composite-Semantik wie in .NET).
        private Func<T, T, int> vergleich;

        public OrderedSequence(T[] items, Func<T, T, int> vergleich)
        {
            this.items = items;
            this.vergleich = vergleich;
        }

        /// <summary>Nachsortierung nach einem int-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, int> keySelector)
        {
            Func<T, T, int> altVergleich = this.vergleich;
            Func<T, T, int> neuer = (a, b) =>
            {
                int alt = altVergleich(a, b);
                if (alt != 0) { return alt; }
                int ka = keySelector(a);
                int kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stabil(neuer, this.items), neuer);
        }

        /// <summary>Nachsortierung nach einem long-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, long> keySelector)
        {
            Func<T, T, int> altVergleich = this.vergleich;
            Func<T, T, int> neuer = (a, b) =>
            {
                int alt = altVergleich(a, b);
                if (alt != 0) { return alt; }
                long ka = keySelector(a);
                long kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stabil(neuer, this.items), neuer);
        }

        /// <summary>Nachsortierung nach einem string-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, string> keySelector)
        {
            Func<T, T, int> altVergleich = this.vergleich;
            Func<T, T, int> neuer = (a, b) =>
            {
                int alt = altVergleich(a, b);
                if (alt != 0) { return alt; }
                return keySelector(a).CompareTo(keySelector(b));
            };
            return new OrderedSequence<T>(Sorter.Stabil(neuer, this.items), neuer);
        }

        /// <summary>Nachsortierung nach einem double-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, double> keySelector)
        {
            Func<T, T, int> altVergleich = this.vergleich;
            Func<T, T, int> neuer = (a, b) =>
            {
                int alt = altVergleich(a, b);
                if (alt != 0) { return alt; }
                double ka = keySelector(a);
                double kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stabil(neuer, this.items), neuer);
        }

        // Für foreach: liefert einen generischen Enumerator.
        public System.Collections.Generic.IEnumerator<T> GetEnumerator()
        {
            return new OrderedSequenceEnumerator<T>(this.items);
        }
    }
}
