// Stabiler Sortierkern für die LINQ-Erweiterungen (OrderBy/ThenBy).
// Eigene Klasse (statisch), weil generische Typen mit Member-Zugriff im
// Ausdruck ("OrderedSequence<T>.SortiereStabil(...)") noch nicht geparst
// werden — eine nicht-generische Klasse mit generischer Methode genügt.
namespace System.Linq
{
    /// <summary>
    /// Stabiler Merge-Sort (Bottom-Up, iterativ): comparer(a, b) liefert
    /// &lt;0, wenn a vor b gehört. Bei Gleichheit bleibt die bisherige
    /// Reihenfolge erhalten — dadurch funktioniert ThenBy als Nachsortierung.
    /// </summary>
    public static class Sorter
    {
        /// <summary>Sortiert eine Kopie des Arrays stabil; das Eingabe-Array bleibt unverändert.</summary>
        public static E[] Stable<E>(Func<E, E, int> comparer, E[] elements)
        {
            int count = elements.Length;
            if (count <= 1) { return elements; }

            E[] source = new E[count];
            E[] target = new E[count];
            for (int i = 0; i < count; i = i + 1) { source[i] = elements[i]; }

            int width = 1;
            while (width < count)
            {
                for (int left = 0; left < count; left = left + 2 * width)
                {
                    int middle = left + width;
                    int right = left + 2 * width;
                    if (middle > count) { middle = count; }
                    if (right > count) { right = count; }

                    // Mische source[left..middle) mit source[middle..right).
                    // "<= 0" nimmt bei Gleichheit das linke Element zuerst: stabil.
                    int l = left;
                    int r = middle;
                    int writeIndex = left;
                    while (l < middle && r < right)
                    {
                        if (comparer(source[l], source[r]) <= 0)
                        {
                            target[writeIndex] = source[l];
                            l = l + 1;
                        }
                        else
                        {
                            target[writeIndex] = source[r];
                            r = r + 1;
                        }
                        writeIndex = writeIndex + 1;
                    }
                    while (l < middle) { target[writeIndex] = source[l]; l = l + 1; writeIndex = writeIndex + 1; }
                    while (r < right) { target[writeIndex] = source[r]; r = r + 1; writeIndex = writeIndex + 1; }
                }

                // target wird zur neuen Quelle für die nächste Runde.
                for (int i = 0; i < count; i = i + 1) { source[i] = target[i]; }
                width = width * 2;
            }
            return source;
        }
    }
}
