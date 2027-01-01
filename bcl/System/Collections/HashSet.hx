// Die Menge: doppelte Elemente werden beim Hinzufügen verworfen.
// Implementierung als lineare Menge (== über alle Elemente) — reine HCS
// ohne Hashing; für kleine bis mittlere Mengen völlig ausreichend.
namespace System.Collections
{
    public class HashSet<T> : System.Collections.IEnumerable<T>
    {
        private List<T> items;

        public HashSet()
        {
            this.items = new List<T>();
        }

        public HashSet(IEnumerable<T> source)
        {
            this.items = new List<T>();
            foreach (T element in source)
            {
                this.Add(element);
            }
        }

        public int Count
        {
            get { return this.items.Count; }
        }

        /// <summary>Fügt ein Element hinzu; false, wenn es schon enthalten war.</summary>
        public bool Add(T item)
        {
            if (this.items.Contains(item)) { return false; }
            this.items.Add(item);
            return true;
        }

        public bool Contains(T item)
        {
            return this.items.Contains(item);
        }

        /// <summary>Entfernt ein Element; false, wenn es nicht enthalten war.</summary>
        public bool Remove(T item)
        {
            for (int i = 0; i < this.items.Count; i++)
            {
                if (this.items[i] == item)
                {
                    this.items.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public void Clear()
        {
            this.items.Clear();
        }

        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            return this.items.GetEnumerator();
        }
    }
}
