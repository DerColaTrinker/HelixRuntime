// Eine dynamische generische Liste. Implementiert IEnumerable<T>, damit
// foreach funktioniert. Zeigt in HCS: Generics, Interfaces, Indexer.
using System.Linq;

namespace System.Collections
{
    public class List<T> : System.Collections.IEnumerable<T>
    {
        private T[] items = new T[4];
        private int count = 0;

        public List()
        {
            this.items = new T[4];
            this.count = 0;
        }

        public int Count
        {
            get { return this.count; }
        }

        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= this.count)
                {
                    throw new IndexOutOfRangeException("Der Index liegt außerhalb des gültigen Bereichs.");
                }
                return this.items[index];
            }
            set
            {
                if (index < 0 || index >= this.count)
                {
                    throw new IndexOutOfRangeException("Der Index liegt außerhalb des gültigen Bereichs.");
                }
                this.items[index] = value;
            }
        }

        public int Add(T item)
        {
            if (this.count == this.items.Length)
            {
                T[] newBuffer = new T[this.items.Length * 2];
                for (int i = 0; i < this.items.Length; i = i + 1)
                {
                    newBuffer[i] = this.items[i];
                }
                this.items = newBuffer;
            }
            this.items[this.count] = item;
            this.count = this.count + 1;
            return this.count - 1;
        }

        public bool Contains(T item)
        {
            for (int i = 0; i < this.count; i = i + 1)
            {
                if (this.items[i] == item)
                {
                    return true;
                }
            }
            return false;
        }

        public void Clear()
        {
            this.items = new T[4];
            this.count = 0;
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= this.count)
            {
                throw new IndexOutOfRangeException("Der Index liegt außerhalb des gültigen Bereichs.");
            }
            for (int i = index; i < this.count - 1; i = i + 1)
            {
                this.items[i] = this.items[i + 1];
            }
            this.count = this.count - 1;
            this.items[this.count] = null;
        }

        /// <summary>Sortiert die Liste stabil nach einer Vergleichsfunktion (&lt;0, 0, &gt;0).</summary>
        public void Sort(Func<T, T, int> compare)
        {
            T[] feld = new T[this.count];
            for (int i = 0; i < this.count; i++) { feld[i] = this.items[i]; }
            T[] sortiert = Sorter.Stable(compare, feld);
            for (int i = 0; i < this.count; i++) { this.items[i] = sortiert[i]; }
        }

        /// <summary>Sortiert die Liste stabil nach einem int-Schlüssel.</summary>
        public void SortBy(Func<T, int> keySelector)
        {
            this.Sort((a, b) =>
            {
                int keyA = keySelector(a);
                int keyB = keySelector(b);
                if (keyA < keyB) { return -1; }
                if (keyA > keyB) { return 1; }
                return 0;
            });
        }

        // Für foreach: liefert einen generischen Enumerator.
        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            return new ListEnumerator<T>(this.items, this.count);
        }
    }

    // Getrennte Enumerator-Klasse (verschachtelte Klassen gibt es noch nicht).
    // Implementiert IEnumerator<T>: Current liefert den Elementtyp direkt.
    public class ListEnumerator<T> : System.Collections.IEnumerator<T>
    {
        private T[] items = new T[4];
        private int count = 0;
        private int index;

        public ListEnumerator(T[] items, int count)
        {
            this.items = items;
            this.count = count;
            this.index = -1;
        }

        public bool MoveNext()
        {
            this.index = this.index + 1;
            return this.index < this.count;
        }

        public T Current
        {
            get { return this.items[this.index]; }
        }
    }
}
