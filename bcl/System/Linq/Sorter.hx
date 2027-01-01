// Stabiler Sortierkern für die LINQ-Erweiterungen (OrderBy/ThenBy).
// Eigene Klasse (statisch), weil generische Typen mit Member-Zugriff im
// Ausdruck noch nicht geparst werden — eine nicht-generische Klasse mit
// generischer Methode genügt.
namespace System.Linq
{
    /// <summary>
    /// Stabiler Merge-Sort (Bottom-Up, iterativ) ÜBER INDIZES: compare(a, b)
    /// vergleicht zwei Indizes (&lt;0 = a zuerst). Bei Gleichheit bleibt die
    /// Eingabe-Reihenfolge erhalten — die Stabilität, die ThenBy braucht.
    /// </summary>
    public static class Sorter
    {
        /// <summary>
        /// Sortiert die Indizes 0..count-1 stabil nach compare und liefert
        /// das Index-Array in Ziel-Reihenfolge.
        /// </summary>
        public static int[] StableIndices(Func<int, int, int> compare, int count)
        {
            int[] source = new int[count];
            int[] target = new int[count];
            for (int i = 0; i < count; i++) { source[i] = i; }
            if (count <= 1) { return source; }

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
                        if (compare(source[l], source[r]) <= 0)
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

        /// <summary>Sortiert eine Kopie des Element-Arrays stabil; das Eingabe-Array bleibt unverändert.</summary>
        public static E[] Stable<E>(Func<E, E, int> compare, E[] elements)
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

                    int l = left;
                    int r = middle;
                    int writeIndex = left;
                    while (l < middle && r < right)
                    {
                        if (compare(source[l], source[r]) <= 0)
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

                for (int i = 0; i < count; i = i + 1) { source[i] = target[i]; }
                width = width * 2;
            }
            return source;
        }
    }
}
