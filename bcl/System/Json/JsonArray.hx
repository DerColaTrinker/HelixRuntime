// Repräsentiert ein JSON-Array mit geordneter Elementliste.
namespace System.Json
{
    public class JsonArray : JsonValue, System.Collections.IEnumerable<JsonValue>
    {
        private List<JsonValue> items;

        public JsonArray()
        {
            this.items = new List<JsonValue>();
        }

        /// Anzahl der Elemente.
        public int Count
        {
            get { return this.items.Count; }
        }

        /// Für foreach (und die LINQ-Erweiterungen) über die Elemente.
        public System.Collections.IEnumerator<JsonValue> GetEnumerator()
        {
            return new JsonArrayEnumerator(this.items);
        }

        // Zugriff über den Index (set ersetzt das Element).
        public JsonValue this[int index]
        {
            get { return this.items[index]; }
            set { this.items[index] = value; }
        }

        /// Hängt ein Element an das Ende an.
        public void Add(JsonValue element)
        {
            this.items.Add(element);
        }
    }

    // Getrennte Enumerator-Klasse (verschachtelte Klassen gibt es noch nicht),
    // wie bei List<T>: konkrete Typen statt generischer Delegation.
    public class JsonArrayEnumerator : System.Collections.IEnumerator<JsonValue>
    {
        private List<JsonValue> items;
        private int index;

        public JsonArrayEnumerator(List<JsonValue> items)
        {
            this.items = items;
            this.index = -1;
        }

        public bool MoveNext()
        {
            this.index = this.index + 1;
            return this.index < this.items.Count;
        }

        public JsonValue Current
        {
            get { return this.items[this.index]; }
        }
    }
}
