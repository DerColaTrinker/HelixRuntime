// Erweiterungsmethoden für IEnumerable<T> — die LINQ-Tür für HCS.
// Die Empfänger-Variable "source" wird bei jedem Aufruf vom Empfängerwert
// geliefert ("liste.First()" ruft First(liste) auf). Alle Operationen sind
// eager (List<T>-Ergebnisse), da HCS noch keine Iteratoren (yield) kennt —
// faule Sequenzen folgen in einer späteren Version.
namespace System.Linq
{
    /// <summary>
    /// Erweiterungsmethoden für alle Sequenzen (IEnumerable&lt;T&gt;):
    /// List&lt;T&gt;, Arrays über ToList, eigene Implementierungen.
    /// </summary>
    public extension class EnumerableExtensions(System.Collections.Generic.IEnumerable<T> source)
    {
        /// <summary>Liefert das erste Element; InvalidOperationException bei einer leeren Sequenz.</summary>
        public T First()
        {
            foreach (T element in source)
            {
                return element;
            }
            throw new InvalidOperationException("Die Sequenz enthält keine Elemente.");
        }

        /// <summary>Liefert das erste Element, das das Prädikat erfüllt.</summary>
        public T First(Func<T, bool> predicate)
        {
            foreach (T element in source)
            {
                if (predicate(element)) { return element; }
            }
            throw new InvalidOperationException("Kein Element erfüllt das Prädikat.");
        }

        /// <summary>Liefert das erste Element oder den Typ-Default (0/null) bei einer leeren Sequenz.</summary>
        public T FirstOrDefault()
        {
            foreach (T element in source)
            {
                return element;
            }
            T[] leer = new T[1];
            return leer[0];
        }

        /// <summary>Liefert das erste passende Element oder den Typ-Default (0/null).</summary>
        public T FirstOrDefault(Func<T, bool> predicate)
        {
            foreach (T element in source)
            {
                if (predicate(element)) { return element; }
            }
            T[] leer = new T[1];
            return leer[0];
        }

        /// <summary>Liefert das letzte Element; InvalidOperationException bei einer leeren Sequenz.</summary>
        public T Last()
        {
            T[] letzter = new T[1];
            bool gefunden = false;
            foreach (T element in source)
            {
                letzter[0] = element;
                gefunden = true;
            }
            if (!gefunden)
            {
                throw new InvalidOperationException("Die Sequenz enthält keine Elemente.");
            }
            return letzter[0];
        }

        /// <summary>Wandelt jedes Element um (eager; entspricht LINQ Select).</summary>
        public List<R> Select<R>(Func<T, R> selector)
        {
            List<R> ergebnis = new List<R>();
            foreach (T element in source)
            {
                ergebnis.Add(selector(element));
            }
            return ergebnis;
        }

        /// <summary>Filtert die Elemente nach dem Prädikat (eager; entspricht LINQ Where).</summary>
        public List<T> Where(Func<T, bool> predicate)
        {
            List<T> ergebnis = new List<T>();
            foreach (T element in source)
            {
                if (predicate(element)) { ergebnis.Add(element); }
            }
            return ergebnis;
        }

        /// <summary>Zählt alle Elemente.</summary>
        public int Count()
        {
            int anzahl = 0;
            foreach (T element in source)
            {
                anzahl = anzahl + 1;
            }
            return anzahl;
        }

        /// <summary>Zählt die Elemente, die das Prädikat erfüllen.</summary>
        public int Count(Func<T, bool> predicate)
        {
            int anzahl = 0;
            foreach (T element in source)
            {
                if (predicate(element)) { anzahl = anzahl + 1; }
            }
            return anzahl;
        }

        /// <summary>true, wenn die Sequenz mindestens ein Element hat.</summary>
        public bool Any()
        {
            foreach (T element in source)
            {
                return true;
            }
            return false;
        }

        /// <summary>true, wenn mindestens ein Element das Prädikat erfüllt.</summary>
        public bool Any(Func<T, bool> predicate)
        {
            foreach (T element in source)
            {
                if (predicate(element)) { return true; }
            }
            return false;
        }

        /// <summary>true, wenn alle Elemente das Prädikat erfüllen (leere Sequenz: true).</summary>
        public bool All(Func<T, bool> predicate)
        {
            foreach (T element in source)
            {
                if (!predicate(element)) { return false; }
            }
            return true;
        }

        /// <summary>true, wenn die Sequenz das Element enthält (Vergleich über Equals).</summary>
        public bool Contains(T item)
        {
            foreach (T element in source)
            {
                if (element.Equals(item)) { return true; }
            }
            return false;
        }

        /// <summary>Kopiert die Sequenz in eine neue List<T>.</summary>
        public List<T> ToList()
        {
            List<T> ergebnis = new List<T>();
            foreach (T element in source)
            {
                ergebnis.Add(element);
            }
            return ergebnis;
        }

        /// <summary>Kopiert die Sequenz in ein neues Array.</summary>
        public T[] ToArray()
        {
            List<T> zwischen = new List<T>();
            foreach (T element in source)
            {
                zwischen.Add(element);
            }
            T[] ergebnis = new T[zwischen.Count];
            for (int i = 0; i < zwischen.Count; i++)
            {
                ergebnis[i] = zwischen[i];
            }
            return ergebnis;
        }

        // ---- Sortieren -------------------------------------------------

        /// <summary>Sortiert aufsteigend nach einem int-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, int> keySelector)
        {
            Func<T, T, int> vergleicher = (a, b) =>
            {
                int ka = keySelector(a);
                int kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            T[] elemente = Sammle(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stabil(vergleicher, elemente), vergleicher);
        }

        /// <summary>Sortiert aufsteigend nach einem long-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, long> keySelector)
        {
            Func<T, T, int> vergleicher = (a, b) =>
            {
                long ka = keySelector(a);
                long kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            T[] elemente = Sammle(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stabil(vergleicher, elemente), vergleicher);
        }

        /// <summary>Sortiert aufsteigend nach einem string-Schlüssel (stabil, lexikographisch).</summary>
        public OrderedSequence<T> OrderBy(Func<T, string> keySelector)
        {
            Func<T, T, int> vergleicher = (a, b) => keySelector(a).CompareTo(keySelector(b));
            T[] elemente = Sammle(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stabil(vergleicher, elemente), vergleicher);
        }

        /// <summary>Sortiert aufsteigend nach einem double-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, double> keySelector)
        {
            Func<T, T, int> vergleicher = (a, b) =>
            {
                double ka = keySelector(a);
                double kb = keySelector(b);
                if (ka < kb) { return -1; }
                if (ka > kb) { return 1; }
                return 0;
            };
            T[] elemente = Sammle(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stabil(vergleicher, elemente), vergleicher);
        }

        // ---- Zusammenführen --------------------------------------------

        /// <summary>Hängt die andere Sequenz ans Ende an (liefert List&lt;T&gt;).</summary>
        public List<T> Concat(IEnumerable<T> other)
        {
            List<T> ergebnis = Sammle(source);
            foreach (T element in other)
            {
                ergebnis.Add(element);
            }
            return ergebnis;
        }

        /// <summary>
        /// Vereinigt beide Sequenzen ohne Duplikate (Vergleich über Equals) —
        /// zuerst die Elemente dieser Sequenz, dann die neuen der anderen.
        /// </summary>
        public List<T> Union(IEnumerable<T> other)
        {
            List<T> ergebnis = new List<T>();
            foreach (T element in source)
            {
                if (!Enthält(ergebnis, element)) { ergebnis.Add(element); }
            }
            foreach (T element in other)
            {
                if (!Enthält(ergebnis, element)) { ergebnis.Add(element); }
            }
            return ergebnis;
        }

        /// <summary>
        /// Differenzmenge: alle Elemente dieser Sequenz, die in der anderen
        /// nicht vorkommen (Vergleich über Equals).
        /// </summary>
        public List<T> Except(IEnumerable<T> other)
        {
            List<T> ausschluss = Sammle(other);
            List<T> ergebnis = new List<T>();
            foreach (T element in source)
            {
                if (!Enthält(ausschluss, element)) { ergebnis.Add(element); }
            }
            return ergebnis;
        }

        /// <summary>
        /// Kombiniert zwei Sequenzen elementweise bis eine endet. Die
        /// Typargumente (U, R) werden explizit angegeben:
        /// "a.Zip&lt;string, string&gt;(b, (x, y) =&gt; x + y)".
        /// </summary>
        public List<R> Zip<U, R>(IEnumerable<U> other, Func<T, U, R> kombiniere)
        {
            List<T> eigene = Sammle(source);
            List<U> andere = Sammle(other);
            int n = Math.Min(eigene.Count, andere.Count);
            List<R> ergebnis = new List<R>();
            for (int i = 0; i < n; i = i + 1)
            {
                ergebnis.Add(kombiniere(eigene[i], andere[i]));
            }
            return ergebnis;
        }

        // ---- Auswählen -------------------------------------------------

        /// <summary>Entfernt Duplikate (Vergleich über Equals, Reihenfolge bleibt).</summary>
        public List<T> Distinct()
        {
            List<T> ergebnis = new List<T>();
            foreach (T element in source)
            {
                if (!Enthält(ergebnis, element)) { ergebnis.Add(element); }
            }
            return ergebnis;
        }

        /// <summary>Dreht die Reihenfolge um.</summary>
        public List<T> Reverse()
        {
            List<T> quelle = Sammle(source);
            List<T> ergebnis = new List<T>();
            for (int i = quelle.Count - 1; i >= 0; i = i - 1)
            {
                ergebnis.Add(quelle[i]);
            }
            return ergebnis;
        }

        /// <summary>Nimmt die ersten n Elemente (weniger, wenn weniger da sind).</summary>
        public List<T> Take(int n)
        {
            List<T> ergebnis = new List<T>();
            int gezogen = 0;
            foreach (T element in source)
            {
                if (gezogen >= n) { break; }
                ergebnis.Add(element);
                gezogen = gezogen + 1;
            }
            return ergebnis;
        }

        /// <summary>Überspringt die ersten n Elemente.</summary>
        public List<T> Skip(int n)
        {
            List<T> ergebnis = new List<T>();
            int übersprungen = 0;
            foreach (T element in source)
            {
                if (übersprungen < n) { übersprungen = übersprungen + 1; continue; }
                ergebnis.Add(element);
            }
            return ergebnis;
        }

        // ---- private Helfer --------------------------------------------

        /// <summary>Sammelt eine Sequenz in eine neue Liste (generischer Helfer).</summary>
        private static List<E> Sammle<E>(IEnumerable<E> quelle)
        {
            List<E> liste = new List<E>();
            foreach (E element in quelle)
            {
                liste.Add(element);
            }
            return liste;
        }

        /// <summary>true, wenn die Liste das Element enthält (Vergleich über Equals).</summary>
        private static bool Enthält(List<T> liste, T item)
        {
            foreach (T element in liste)
            {
                if (element.Equals(item)) { return true; }
            }
            return false;
        }
    }
}
