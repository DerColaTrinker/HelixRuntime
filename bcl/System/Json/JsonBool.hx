// Repräsentiert einen JSON-Wahrheitswert (true/false).
namespace System.Json
{
    public class JsonBool : JsonValue
    {
        private bool value;

        public JsonBool(bool value)
        {
            this.value = value;
        }

        /// Der Wahrheitswert.
        public bool Value
        {
            get { return this.value; }
        }
    }
}
