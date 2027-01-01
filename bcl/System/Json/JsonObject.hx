// Repräsentiert ein JSON-Objekt: Member-Namen mit Werten. Die Namen behalten
// ihre Einfüge-Reihenfolge (Names) — das Wörterbuch selbst sucht linear und
// wirft beim Lese-Zugriff auf fehlende Namen.
using System.Collections;

namespace System.Json
{
    public class JsonObject : JsonValue
    {
        private Dictionary<string, JsonValue> members;
        private List<string> names;

        public JsonObject()
        {
            this.members = new Dictionary<string, JsonValue>();
            this.names = new List<string>();
        }

        /// Anzahl der Member.
        public int Count
        {
            get { return this.names.Count; }
        }

        /// Die Member-Namen in Einfüge-Reihenfolge (zum Durchlaufen).
        public List<string> Names()
        {
            return this.names;
        }

        /// Prüft, ob ein Member existiert.
        public bool ContainsKey(string name)
        {
            return this.members.ContainsKey(name);
        }

        // Zugriff über den Member-Namen (set legt neu an oder ersetzt).
        public JsonValue this[string name]
        {
            get { return this.members[name]; }
            set
            {
                if (!this.members.ContainsKey(name))
                {
                    this.names.Add(name);
                }
                this.members[name] = value;
            }
        }
    }
}
