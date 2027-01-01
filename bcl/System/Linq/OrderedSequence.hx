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
        private Func<T, T, int> comparer;

        public OrderedSequence(T[] items, Func<T, T, int> comparer)
        {
            this.items = items;
            this.comparer = comparer;
        }

        /// <summary>Nachsortierung nach einem int-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, int> keySelector)
        {
            Func<T, T, int> priorComparer = this.comparer;
            Func<T, T, int> combined = (a, b) =>
            {
                int prior = priorComparer(a, b);
                if (prior != 0) { return prior; }
                int keyA = keySelector(a);
                int keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stable(combined, this.items), combined);
        }

        /// <summary>Nachsortierung nach einem long-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, long> keySelector)
        {
            Func<T, T, int> priorComparer = this.comparer;
            Func<T, T, int> combined = (a, b) =>
            {
                int prior = priorComparer(a, b);
                if (prior != 0) { return prior; }
                long keyA = keySelector(a);
                long keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stable(combined, this.items), combined);
        }

        /// <summary>Nachsortierung nach einem string-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, string> keySelector)
        {
            Func<T, T, int> priorComparer = this.comparer;
            Func<T, T, int> combined = (a, b) =>
            {
                int prior = priorComparer(a, b);
                if (prior != 0) { return prior; }
                return keySelector(a).CompareTo(keySelector(b));
            };
            return new OrderedSequence<T>(Sorter.Stable(combined, this.items), combined);
        }

        /// <summary>Nachsortierung nach einem double-Schlüssel (innerhalb gleicher Gruppen).</summary>
        public OrderedSequence<T> ThenBy(Func<T, double> keySelector)
        {
            Func<T, T, int> priorComparer = this.comparer;
            Func<T, T, int> combined = (a, b) =>
            {
                int prior = priorComparer(a, b);
                if (prior != 0) { return prior; }
                double keyA = keySelector(a);
                double keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            return new OrderedSequence<T>(Sorter.Stable(combined, this.items), combined);
        }

        // Für foreach: liefert einen generischen Enumerator.
        public System.Collections.Generic.IEnumerator<T> GetEnumerator()
        {
            return new OrderedSequenceEnumerator<T>(this.items);
        }
    }
}
