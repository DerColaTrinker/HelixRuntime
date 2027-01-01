// Enumerator für OrderedSequence<T> (separate Klasse — verschachtelte
// Klassen gibt es noch nicht; gleiche Trennung wie ArrayListEnumerator).
namespace System.Linq
{
    public class OrderedSequenceEnumerator<T> : System.Collections.Generic.IEnumerator<T>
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
