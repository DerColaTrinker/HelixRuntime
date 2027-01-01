// Geordnete Sequenz: Ergebnis von OrderBy/ThenBy. LAZY wie in .NET:
// ThenBy hängt nur eine weitere Schlüssel-Stufe an (O(1)) — materialisiert
// wird EINMAL (bei der ersten Iteration): Quelle sammeln, Keys je Stufe
// EINMAL cachen (Schwartzian-Transform), dann EIN stabiler Sortierlauf
// über die Indizes. Der Composite-Vergleich läuft KOMPLETT im
// Vergleichs-Lambda (ein Frame pro Vergleich): Stufe 0 primär, Stufe 1 als
// Tiebreak, … Bei totaler Gleichheit zählt die Eingabe-Reihenfolge.
namespace System.Linq
{
    /// <summary>
    /// Ergebnis von OrderBy — eine Sequenz mit fester Ordnung. Implementiert
    /// IEnumerable&lt;T&gt;, damit alle anderen Erweiterungen (Where, Count,
    /// First, …) direkt darauf arbeiten.
    /// </summary>
    public class OrderedSequence<T> : System.Collections.IEnumerable<T>
    {
        private System.Collections.IEnumerable<T> source;
        private List<SortLevel<T>> levels;
        private bool materialisiert;
        private T[] items;

        public OrderedSequence(System.Collections.IEnumerable<T> source, Func<T, int> keySelector)
        {
            this.source = source;
            this.levels = new List<SortLevel<T>>();
            this.levels.Add(new SortLevel<T>(keySelector));
        }

        public OrderedSequence(System.Collections.IEnumerable<T> source, Func<T, long> keySelector)
        {
            this.source = source;
            this.levels = new List<SortLevel<T>>();
            this.levels.Add(new SortLevel<T>(keySelector));
        }

        public OrderedSequence(System.Collections.IEnumerable<T> source, Func<T, string> keySelector)
        {
            this.source = source;
            this.levels = new List<SortLevel<T>>();
            this.levels.Add(new SortLevel<T>(keySelector));
        }

        public OrderedSequence(System.Collections.IEnumerable<T> source, Func<T, double> keySelector)
        {
            this.source = source;
            this.levels = new List<SortLevel<T>>();
            this.levels.Add(new SortLevel<T>(keySelector));
        }

        /// <summary>Nachsortierung nach einem int-Schlüssel (hängt nur eine Stufe an).</summary>
        public OrderedSequence<T> ThenBy(Func<T, int> keySelector)
        {
            this.levels.Add(new SortLevel<T>(keySelector));
            this.materialisiert = false; // Cache verwerfen — nächster Lauf nutzt alle Stufen
            return this;
        }

        /// <summary>Nachsortierung nach einem long-Schlüssel (hängt nur eine Stufe an).</summary>
        public OrderedSequence<T> ThenBy(Func<T, long> keySelector)
        {
            this.levels.Add(new SortLevel<T>(keySelector));
            this.materialisiert = false;
            return this;
        }

        /// <summary>Nachsortierung nach einem string-Schlüssel (hängt nur eine Stufe an).</summary>
        public OrderedSequence<T> ThenBy(Func<T, string> keySelector)
        {
            this.levels.Add(new SortLevel<T>(keySelector));
            this.materialisiert = false;
            return this;
        }

        /// <summary>Nachsortierung nach einem double-Schlüssel (hängt nur eine Stufe an).</summary>
        public OrderedSequence<T> ThenBy(Func<T, double> keySelector)
        {
            this.levels.Add(new SortLevel<T>(keySelector));
            this.materialisiert = false;
            return this;
        }

        /// <summary>
        /// Materialisiert: Quelle sammeln, dann EIN stabiler Sortierlauf mit
        /// einem Composite-Comparer über alle Stufen (Stufe 0 primär, Stufe 1
        /// als Tiebreak, …). Bei genau EINER Stufe (der Normalfall) vergleicht
        /// das Lambda den Selektor direkt — ohne Stufen-Dispatch-Frame.
        /// Mehrfache Iteration kommt aus dem Cache.
        /// </summary>
        private void Materialize()
        {
            if (this.materialisiert) { return; }

            // Quelle sammeln.
            List<T> liste = new List<T>();
            foreach (T element in this.source) { liste.Add(element); }
            T[] quelle = new T[liste.Count];
            for (int i = 0; i < liste.Count; i++) { quelle[i] = liste[i]; }

            // Stufen als Array: LdElem statt List-Indexer (kein Frame pro Zugriff).
            int stufenAnzahl = this.levels.Count;
            SortLevel<T>[] stufenArray = new SortLevel<T>[stufenAnzahl];
            for (int k = 0; k < stufenAnzahl; k++) { stufenArray[k] = this.levels[k]; }

            Func<T, T, int> comparer;
            if (stufenAnzahl == 1)
            {
                // Direkt-Pfad: der häufigste Fall — der Selektor wird direkt
                // im Lambda verglichen (kein Dispatch-Frame pro Stufe).
                SortLevel<T> einzige = stufenArray[0];
                if (einzige.HasInt)
                {
                    Func<T, int> selector = einzige.IntSelector;
                    comparer = (a, b) =>
                    {
                        int keyA = selector(a);
                        int keyB = selector(b);
                        if (keyA < keyB) { return -1; }
                        if (keyA > keyB) { return 1; }
                        return 0;
                    };
                }
                else if (einzige.HasLong)
                {
                    Func<T, long> selector = einzige.LongSelector;
                    comparer = (a, b) =>
                    {
                        long keyA = selector(a);
                        long keyB = selector(b);
                        if (keyA < keyB) { return -1; }
                        if (keyA > keyB) { return 1; }
                        return 0;
                    };
                }
                else if (einzige.HasString)
                {
                    Func<T, string> selector = einzige.StringSelector;
                    comparer = (a, b) => selector(a).CompareTo(selector(b));
                }
                else
                {
                    Func<T, double> selector = einzige.DoubleSelector;
                    comparer = (a, b) =>
                    {
                        double keyA = selector(a);
                        double keyB = selector(b);
                        if (keyA < keyB) { return -1; }
                        if (keyA > keyB) { return 1; }
                        return 0;
                    };
                }
            }
            else
            {
                // Mehrere Stufen: Composite über das Stufen-Array (Stufe 0
                // primär, dann Tiebreaks — bei totaler Gleichheit zählt die
                // Stabilität, also die Eingabe-Reihenfolge).
                comparer = (a, b) =>
                {
                    for (int k = 0; k < stufenAnzahl; k++)
                    {
                        int ergebnis = stufenArray[k].CompareElements(a, b);
                        if (ergebnis != 0) { return ergebnis; }
                    }
                    return 0;
                };
            }
            this.items = Sorter.Stable(comparer, quelle);
            this.materialisiert = true;
        }

        // Für foreach: liefert einen generischen Enumerator.
        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            this.Materialize();
            return new OrderedSequenceEnumerator<T>(this.items);
        }
    }
}
