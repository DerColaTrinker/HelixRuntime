// Ein einfaches generisches Wörterbuch mit linearer Suche (für v1 völlig
// ausreichend und gut lesbar). Schlüssel werden mit == verglichen.
namespace System.Collections
{
    public class Dictionary<K, V>
    {
        private K[] keys;
        private V[] values;
        private int count;

        public Dictionary()
        {
            this.keys = new K[8];
            this.values = new V[8];
            this.count = 0;
        }

        public int Count
        {
            get { return this.count; }
        }

        // Zugriff über den Schlüssel (Indexer).
        public V this[K key]
        {
            get
            {
                int index = this.FindSlot(key);
                if (index < 0)
                {
                    throw new IndexOutOfRangeException("Der Schlüssel ist nicht im Wörterbuch enthalten.");
                }
                return this.values[index];
            }
            set
            {
                int index = this.FindSlot(key);
                if (index >= 0)
                {
                    this.values[index] = value;
                    return;
                }
                this.AddInternal(key, value);
            }
        }

        public bool ContainsKey(K key)
        {
            return this.FindSlot(key) >= 0;
        }

        public void Add(K key, V value)
        {
            if (this.ContainsKey(key))
            {
                throw new InvalidOperationException("Der Schlüssel ist bereits im Wörterbuch enthalten.");
            }
            this.AddInternal(key, value);
        }

        public void Remove(K key)
        {
            int index = this.FindSlot(key);
            if (index < 0) return;
            for (int i = index; i < this.count - 1; i = i + 1)
            {
                this.keys[i] = this.keys[i + 1];
                this.values[i] = this.values[i + 1];
            }
            this.count = this.count - 1;
            this.keys[this.count] = null;
            this.values[this.count] = null;
        }

        public void Clear()
        {
            this.keys = new K[8];
            this.values = new V[8];
            this.count = 0;
        }

        private int FindSlot(K key)
        {
            for (int i = 0; i < this.count; i = i + 1)
            {
                if (this.keys[i] == key)
                {
                    return i;
                }
            }
            return -1;
        }

        private void AddInternal(K key, V value)
        {
            if (this.count == this.keys.Length)
            {
                K[] newKeys = new K[this.keys.Length * 2];
                V[] newValues = new V[this.values.Length * 2];
                for (int i = 0; i < this.keys.Length; i = i + 1)
                {
                    newKeys[i] = this.keys[i];
                    newValues[i] = this.values[i];
                }
                this.keys = newKeys;
                this.values = newValues;
            }
            this.keys[this.count] = key;
            this.values[this.count] = value;
            this.count = this.count + 1;
        }
    }
}
