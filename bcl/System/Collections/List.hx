// Eine dynamische generische Liste. Implementiert IEnumerable<T>, damit
// foreach funktioniert. Zeigt in HCS: Generics, Interfaces, Indexer.
namespace System.Collections
{
    public class List<T> : System.Collections.Generic.IEnumerable<T>
    {
        private T[] items;
        private int count;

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
                T[] neu = new T[this.items.Length * 2];
                for (int i = 0; i < this.items.Length; i = i + 1)
                {
                    neu[i] = this.items[i];
                }
                this.items = neu;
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

        // Für foreach: liefert einen generischen Enumerator.
        public System.Collections.Generic.IEnumerator<T> GetEnumerator()
        {
            return new ListEnumerator<T>(this.items, this.count);
        }
    }

    // Getrennte Enumerator-Klasse (verschachtelte Klassen gibt es noch nicht).
    // Implementiert IEnumerator<T>: Current liefert den Elementtyp direkt.
    public class ListEnumerator<T> : System.Collections.Generic.IEnumerator<T>
    {
        private T[] items;
        private int count;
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
