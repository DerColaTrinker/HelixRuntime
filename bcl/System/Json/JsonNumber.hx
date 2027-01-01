// Repräsentiert eine JSON-Zahl. Intern als double — Ganzzahlen jenseits
// von 2^53 verlieren Genauigkeit (wie in JavaScript auch).
namespace System.Json
{
    public class JsonNumber : JsonValue
    {
        private double value;

        public JsonNumber(double value)
        {
            this.value = value;
        }

        /// Der Zahlenwert.
        public double Value
        {
            get { return this.value; }
        }
    }
}
