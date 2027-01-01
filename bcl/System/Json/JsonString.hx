// Repräsentiert eine JSON-Zeichenkette. Beim Lesen löst der JsonReader
// alle Escape-Sequenzen auf, beim Schreiben escapet der JsonWriter wieder.
namespace System.Json
{
    public class JsonString : JsonValue
    {
        private string value;

        public JsonString(string value)
        {
            this.value = value;
        }

        /// Der Text (ohne Anführungszeichen und Escapes).
        public string Value
        {
            get { return this.value; }
        }
    }
}
