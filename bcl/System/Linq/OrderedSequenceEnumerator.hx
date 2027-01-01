// Enumerator für OrderedSequence<T> (separate Klasse — verschachtelte
// Klassen gibt es in HCS noch nicht).
namespace System.Linq
{
    public class OrderedSequenceEnumerator<T> : System.Collections.IEnumerator<T>
    {
        private T[] items;
        private int index;

        public OrderedSequenceEnumerator(T[] items)
        {
            this.items = items;
            this.index = -1;
        }

        public bool MoveNext()
        {
            this.index = this.index + 1;
            return this.index < this.items.Length;
        }

        public T Current
        {
            get { return this.items[this.index]; }
        }
    }
}
