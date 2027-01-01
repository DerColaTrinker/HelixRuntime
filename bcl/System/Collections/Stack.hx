// Der Stapel: LIFO — Push legt oben ab, Pop nimmt von oben.
// Enumeration läuft wie in .NET von oben nach unten.
namespace System.Collections
{
    public class Stack<T> : System.Collections.IEnumerable<T>
    {
        private T[] items = new T[8];
        private int count = 0;

        public Stack()
        {
            this.items = new T[8];
            this.count = 0;
        }

        public int Count
        {
            get { return this.count; }
        }

        /// <summary>Legt ein Element oben auf den Stapel.</summary>
        public void Push(T item)
        {
            if (this.count == this.items.Length)
            {
                T[] grown = new T[this.items.Length * 2];
                for (int i = 0; i < this.count; i++) { grown[i] = this.items[i]; }
                this.items = grown;
            }
            this.items[this.count] = item;
            this.count = this.count + 1;
        }

        /// <summary>Nimmt das oberste Element; InvalidOperationException bei leerem Stapel.</summary>
        public T Pop()
        {
            if (this.count == 0)
            {
                throw new InvalidOperationException("Der Stapel ist leer.");
            }
            this.count = this.count - 1;
            T element = this.items[this.count];
            this.items[this.count] = null;
            return element;
        }

        /// <summary>Das oberste Element (bleibt auf dem Stapel).</summary>
        public T Peek()
        {
            if (this.count == 0)
            {
                throw new InvalidOperationException("Der Stapel ist leer.");
            }
            return this.items[this.count - 1];
        }

        public bool Contains(T item)
        {
            for (int i = 0; i < this.count; i++)
            {
                if (this.items[i] == item) { return true; }
            }
            return false;
        }

        public void Clear()
        {
            this.items = new T[8];
            this.count = 0;
        }

        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            return new StackEnumerator<T>(this.items, this.count);
        }
    }

    // Getrennte Enumerator-Klasse: von oben nach unten (LIFO, wie in .NET).
    public class StackEnumerator<T> : System.Collections.IEnumerator<T>
    {
        private T[] items;
        private int index;

        public StackEnumerator(T[] items, int count)
        {
            this.items = items;
            this.index = count;
        }

        public bool MoveNext()
        {
            this.index = this.index - 1;
            return this.index >= 0;
        }

        public T Current
        {
            get { return this.items[this.index]; }
        }
    }
}
