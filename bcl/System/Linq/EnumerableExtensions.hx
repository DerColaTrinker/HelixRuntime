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
    }
}
