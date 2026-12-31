// Eine einfache dynamische Liste (wie die nicht-generische ArrayList aus
// .NET 1.0). Zeigt in HCS: Felder, Arrays, Properties, Indexer, Schleifen
// und Interface-Implementierung (foreach funktioniert damit).
namespace System.Collections
{
    public class ArrayList : IEnumerable
    {
        private object[] items;
        private int count;

        public ArrayList()
        {
            this.items = new object[4];
            this.count = 0;
        }

        // Anzahl der enthaltenen Elemente.
        public int Count
        {
            get { return this.count; }
        }

        // Indexer: liste[i] lesen und schreiben.
        public object this[int index]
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

        // Hängt ein Element an (vergrößert das interne Array bei Bedarf).
        public int Add(object item)
        {
            if (this.count == this.items.Length)
            {
                object[] neu = new object[this.items.Length * 2];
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

        // Entfernt alle Elemente.
        public void Clear()
        {
            this.items = new object[4];
            this.count = 0;
        }

        // Prüft (per ==), ob das Element enthalten ist.
        public bool Contains(object item)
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

        // Entfernt das Element an der Position und rückt die restlichen auf.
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

        // Für foreach: liefert einen Enumerator über die Liste.
        public IEnumerator GetEnumerator()
        {
            return new ArrayListEnumerator(this);
        }
    }
}
