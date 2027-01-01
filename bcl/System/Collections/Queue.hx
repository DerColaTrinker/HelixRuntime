// Die Warteschlange: FIFO — Enqueue hinten an, Dequeue vorne weg.
// Ringpuffer: head wandert mit, bei Voll wird vergrößert und ab head
// kompakt umkopiert.
namespace System.Collections
{
    public class Queue<T> : System.Collections.IEnumerable<T>
    {
        private T[] items = new T[8];
        private int head = 0;
        private int count = 0;

        public Queue()
        {
            this.items = new T[8];
            this.head = 0;
            this.count = 0;
        }

        public int Count
        {
            get { return this.count; }
        }

        /// <summary>Hängt ein Element hinten an die Warteschlange.</summary>
        public void Enqueue(T item)
        {
            if (this.count == this.items.Length)
            {
                T[] grown = new T[this.items.Length * 2];
                for (int i = 0; i < this.count; i++) { grown[i] = this.items[(this.head + i) % this.items.Length]; }
                this.items = grown;
                this.head = 0;
            }
            this.items[(this.head + this.count) % this.items.Length] = item;
            this.count = this.count + 1;
        }

        /// <summary>Nimmt das vorderste Element; InvalidOperationException bei leerer Warteschlange.</summary>
        public T Dequeue()
        {
            if (this.count == 0)
            {
                throw new InvalidOperationException("Die Warteschlange ist leer.");
            }
            T element = this.items[this.head];
            this.items[this.head] = null;
            this.head = (this.head + 1) % this.items.Length;
            this.count = this.count - 1;
            return element;
        }

        /// <summary>Das vorderste Element (bleibt in der Warteschlange).</summary>
        public T Peek()
        {
            if (this.count == 0)
            {
                throw new InvalidOperationException("Die Warteschlange ist leer.");
            }
            return this.items[this.head];
        }

        public bool Contains(T item)
        {
            for (int i = 0; i < this.count; i++)
            {
                if (this.items[(this.head + i) % this.items.Length] == item) { return true; }
            }
            return false;
        }

        public void Clear()
        {
            this.items = new T[8];
            this.head = 0;
            this.count = 0;
        }

        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            return new QueueEnumerator<T>(this.items, this.head, this.count);
        }
    }

    // Getrennte Enumerator-Klasse: von vorn nach hinten (FIFO, wie in .NET).
    public class QueueEnumerator<T> : System.Collections.IEnumerator<T>
    {
        private T[] items;
        private int position;
        private int remaining;

        public QueueEnumerator(T[] items, int head, int count)
        {
            this.items = items;
            this.position = head;
            this.remaining = count;
        }

        public bool MoveNext()
        {
            this.remaining = this.remaining - 1;
            if (this.remaining < 0) { return false; }
            this.position = (this.position + 1) % this.items.Length;
            return true;
        }

        public T Current
        {
            get { return this.items[(this.position + this.items.Length - 1) % this.items.Length]; }
        }
    }
}
