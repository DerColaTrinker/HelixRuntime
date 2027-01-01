// Stabiler Sortierkern für die LINQ-Erweiterungen (OrderBy/ThenBy).
// Eigene Klasse (statisch), weil generische Typen mit Member-Zugriff im
// Ausdruck ("OrderedSequence<T>.SortiereStabil(...)") noch nicht geparst
// werden — eine nicht-generische Klasse mit generischer Methode genügt.
namespace System.Linq
{
    /// <summary>
    /// Stabiler Merge-Sort (Bottom-Up, iterativ): vergleicher(a, b) liefert
    /// &lt;0, wenn a vor b gehört. Bei Gleichheit bleibt die bisherige
    /// Reihenfolge erhalten — dadurch funktioniert ThenBy als Nachsortierung.
    /// </summary>
    public static class Sorter
    {
        /// <summary>Sortiert eine Kopie des Arrays stabil; das Eingabe-Array bleibt unverändert.</summary>
        public static E[] Stabil<E>(Func<E, E, int> vergleicher, E[] elemente)
        {
            int anzahl = elemente.Length;
            if (anzahl <= 1) { return elemente; }

            E[] quelle = new E[anzahl];
            E[] ziel = new E[anzahl];
            for (int i = 0; i < anzahl; i = i + 1) { quelle[i] = elemente[i]; }

            int breite = 1;
            while (breite < anzahl)
            {
                for (int links = 0; links < anzahl; links = links + 2 * breite)
                {
                    int mitte = links + breite;
                    int rechts = links + 2 * breite;
                    if (mitte > anzahl) { mitte = anzahl; }
                    if (rechts > anzahl) { rechts = anzahl; }

                    // Mische quelle[links..mitte) mit quelle[mitte..rechts).
                    // "<= 0" nimmt bei Gleichheit das linke Element zuerst: stabil.
                    int l = links;
                    int r = mitte;
                    int schreib = links;
                    while (l < mitte && r < rechts)
                    {
                        if (vergleicher(quelle[l], quelle[r]) <= 0)
                        {
                            ziel[schreib] = quelle[l];
                            l = l + 1;
                        }
                        else
                        {
                            ziel[schreib] = quelle[r];
                            r = r + 1;
                        }
                        schreib = schreib + 1;
                    }
                    while (l < mitte) { ziel[schreib] = quelle[l]; l = l + 1; schreib = schreib + 1; }
                    while (r < rechts) { ziel[schreib] = quelle[r]; r = r + 1; schreib = schreib + 1; }
                }

                // ziel wird zur neuen Quelle für die nächste Runde.
                for (int i = 0; i < anzahl; i = i + 1) { quelle[i] = ziel[i]; }
                breite = breite * 2;
            }
            return quelle;
        }
    }
}
