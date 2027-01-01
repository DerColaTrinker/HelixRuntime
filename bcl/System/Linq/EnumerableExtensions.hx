// Erweiterungsmethoden für IEnumerable<T> — die LINQ-Tür für HCS.
// Die Empfänger-Variable "source" wird bei jedem Aufruf vom Empfängerwert
// geliefert ("liste.First()" ruft First(liste) auf).
//
// Lazy-Pull wie in .NET: Where/Select/Take/Skip sind Iterator-Methoden
// (yield return — die VM friert den Frame ein). Eine Kette läuft in EINEM
// Durchlauf ohne Zwischenlisten; First/Count brechen früh ab.
// Materialisieren nur die Terminal-Operationen (ToList, ToArray, OrderBy,
// Concat, Union, …).
namespace System.Linq
{
    /// <summary>
    /// Erweiterungsmethoden für alle Sequenzen (IEnumerable&lt;T&gt;):
    /// List&lt;T&gt;, Arrays über ToList, eigene Implementierungen.
    /// </summary>
    public extension class EnumerableExtensions(System.Collections.IEnumerable<T> source)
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

        /// <summary>Wandelt jedes Element um (lazy; entspricht LINQ Select) —
        /// Materialisierung über ToList.</summary>
        public System.Collections.IEnumerable<R> Select<R>(Func<T, R> selector)
        {
            foreach (T element in source)
            {
                yield return selector(element);
            }
        }

        /// <summary>Filtert die Elemente nach dem Prädikat (lazy; entspricht LINQ Where) —
        /// Materialisierung über ToList.</summary>
        public System.Collections.IEnumerable<T> Where(Func<T, bool> predicate)
        {
            foreach (T element in source)
            {
                if (predicate(element)) { yield return element; }
            }
        }

        /// <summary>Zählt alle Elemente.</summary>
        public int Count()
        {
            int count = 0;
            foreach (T element in source)
            {
                count = count + 1;
            }
            return count;
        }

        /// <summary>Zählt die Elemente, die das Prädikat erfüllen.</summary>
        public int Count(Func<T, bool> predicate)
        {
            int count = 0;
            foreach (T element in source)
            {
                if (predicate(element)) { count = count + 1; }
            }
            return count;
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
            List<T> result = new List<T>();
            foreach (T element in source)
            {
                result.Add(element);
            }
            return result;
        }

        /// <summary>Kopiert die Sequenz in ein neues Array.</summary>
        public T[] ToArray()
        {
            List<T> intermediate = new List<T>();
            foreach (T element in source)
            {
                intermediate.Add(element);
            }
            T[] result = new T[intermediate.Count];
            for (int i = 0; i < intermediate.Count; i++)
            {
                result[i] = intermediate[i];
            }
            return result;
        }

        // ---- Sortieren -------------------------------------------------

        /// <summary>Sortiert aufsteigend nach einem int-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, int> keySelector)
        {
            Func<T, T, int> comparer = (a, b) =>
            {
                int keyA = keySelector(a);
                int keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            T[] elements = Collect(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stable(comparer, elements), comparer);
        }

        /// <summary>Sortiert aufsteigend nach einem long-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, long> keySelector)
        {
            Func<T, T, int> comparer = (a, b) =>
            {
                long keyA = keySelector(a);
                long keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            T[] elements = Collect(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stable(comparer, elements), comparer);
        }

        /// <summary>Sortiert aufsteigend nach einem string-Schlüssel (stabil, lexikographisch).</summary>
        public OrderedSequence<T> OrderBy(Func<T, string> keySelector)
        {
            Func<T, T, int> comparer = (a, b) => keySelector(a).CompareTo(keySelector(b));
            T[] elements = Collect(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stable(comparer, elements), comparer);
        }

        /// <summary>Sortiert aufsteigend nach einem double-Schlüssel (stabil).</summary>
        public OrderedSequence<T> OrderBy(Func<T, double> keySelector)
        {
            Func<T, T, int> comparer = (a, b) =>
            {
                double keyA = keySelector(a);
                double keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            };
            T[] elements = Collect(source).ToArray();
            return new OrderedSequence<T>(Sorter.Stable(comparer, elements), comparer);
        }

        // ---- Zusammenführen --------------------------------------------

        /// <summary>Hängt die andere Sequenz ans Ende an (liefert List&lt;T&gt;).</summary>
        public List<T> Concat(IEnumerable<T> other)
        {
            List<T> result = Collect(source);
            foreach (T element in other)
            {
                result.Add(element);
            }
            return result;
        }

        /// <summary>
        /// Vereinigt beide Sequenzen ohne Duplikate (Vergleich über Equals) —
        /// zuerst die Elemente dieser Sequenz, dann die neuen der anderen.
        /// </summary>
        public List<T> Union(IEnumerable<T> other)
        {
            List<T> result = new List<T>();
            foreach (T element in source)
            {
                if (!ContainsItem(result, element)) { result.Add(element); }
            }
            foreach (T element in other)
            {
                if (!ContainsItem(result, element)) { result.Add(element); }
            }
            return result;
        }

        /// <summary>
        /// Differenzmenge: alle Elemente dieser Sequenz, die in der anderen
        /// nicht vorkommen (Vergleich über Equals).
        /// </summary>
        public List<T> Except(IEnumerable<T> other)
        {
            List<T> excluded = Collect(other);
            List<T> result = new List<T>();
            foreach (T element in source)
            {
                if (!ContainsItem(excluded, element)) { result.Add(element); }
            }
            return result;
        }

        /// <summary>
        /// Kombiniert zwei Sequenzen elementweise bis eine endet. Die
        /// Typargumente (U, R) werden explizit angegeben:
        /// "a.Zip&lt;string, string&gt;(b, (x, y) =&gt; x + y)".
        /// </summary>
        public List<R> Zip<U, R>(IEnumerable<U> other, Func<T, U, R> kombiniere)
        {
            List<T> ownItems = Collect(source);
            List<U> otherItems = Collect(other);
            int n = Math.Min(ownItems.Count, otherItems.Count);
            List<R> result = new List<R>();
            for (int i = 0; i < n; i = i + 1)
            {
                result.Add(kombiniere(ownItems[i], otherItems[i]));
            }
            return result;
        }

        // ---- Auswählen -------------------------------------------------

        /// <summary>Entfernt Duplikate (Vergleich über Equals, Reihenfolge bleibt).</summary>
        public List<T> Distinct()
        {
            List<T> result = new List<T>();
            foreach (T element in source)
            {
                if (!ContainsItem(result, element)) { result.Add(element); }
            }
            return result;
        }

        /// <summary>Dreht die Reihenfolge um.</summary>
        public List<T> Reverse()
        {
            List<T> sourceItems = Collect(source);
            List<T> result = new List<T>();
            for (int i = sourceItems.Count - 1; i >= 0; i = i - 1)
            {
                result.Add(sourceItems[i]);
            }
            return result;
        }

        /// <summary>Die ersten n Elemente (lazy; hört nach n auf zu ziehen).</summary>
        public System.Collections.IEnumerable<T> Take(int n)
        {
            int rest = n;
            foreach (T element in source)
            {
                if (rest <= 0) { yield break; }
                yield return element;
                rest = rest - 1;
            }
        }

        /// <summary>Überspringt die ersten n Elemente (lazy; ein Durchlauf).</summary>
        public System.Collections.IEnumerable<T> Skip(int n)
        {
            int rest = n;
            foreach (T element in source)
            {
                if (rest > 0) { rest = rest - 1; continue; }
                yield return element;
            }
        }

        // ---- private Helfer --------------------------------------------

        /// <summary>Sammelt eine Sequenz in eine neue Liste (generischer Helfer).</summary>
        private static List<E> Collect<E>(IEnumerable<E> sequence)
        {
            List<E> list = new List<E>();
            foreach (E element in sequence)
            {
                list.Add(element);
            }
            return list;
        }

        /// <summary>true, wenn die Liste das Element enthält (Vergleich über Equals).</summary>
        private static bool ContainsItem(List<T> list, T item)
        {
            foreach (T element in list)
            {
                if (element.Equals(item)) { return true; }
            }
            return false;
        }
    }
}
