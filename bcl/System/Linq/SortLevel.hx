// Eine Sortier-Stufe (OrderBy/ThenBy): hält den Selektor EINER Stufe und
// vergleicht zwei Elemente typgenau danach. Die OrderedSequence verkettet
// die Stufen zu einem Composite-Comparer — EIN Sortierlauf für alle Stufen
// (statt einer kompletten Re-Sortierung pro ThenBy, wie noch in v1).
namespace System.Linq
{
    public class SortLevel<T>
    {
        private Func<T, int>? intSelector;
        private Func<T, long>? longSelector;
        private Func<T, string>? stringSelector;
        private Func<T, double>? doubleSelector;

        public SortLevel(Func<T, int> selector) { this.intSelector = selector; }
        public SortLevel(Func<T, long> selector) { this.longSelector = selector; }
        public SortLevel(Func<T, string> selector) { this.stringSelector = selector; }
        public SortLevel(Func<T, double> selector) { this.doubleSelector = selector; }

        public bool HasInt { get { return this.intSelector != null; } }
        public Func<T, int> IntSelector { get { return this.intSelector; } }
        public bool HasLong { get { return this.longSelector != null; } }
        public Func<T, long> LongSelector { get { return this.longSelector; } }
        public bool HasString { get { return this.stringSelector != null; } }
        public Func<T, string> StringSelector { get { return this.stringSelector; } }
        public bool HasDouble { get { return this.doubleSelector != null; } }
        public Func<T, double> DoubleSelector { get { return this.doubleSelector; } }

        /// <summary>Vergleicht zwei Elemente nach dem Selektor dieser Stufe.</summary>
        public int CompareElements(T a, T b)
        {
            if (this.intSelector != null)
            {
                int keyA = intSelector(a);
                int keyB = intSelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            }
            if (this.longSelector != null)
            {
                long keyA = longSelector(a);
                long keyB = longSelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            }
            if (this.stringSelector != null)
            {
                return stringSelector(a).CompareTo(stringSelector(b));
            }
            double doubleA = doubleSelector(a);
            double doubleB = doubleSelector(b);
            if (doubleA < doubleB) { return -1; }
            if (doubleA > doubleB) { return 1; }
            return 0;
        }
    }
}
