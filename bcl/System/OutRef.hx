// Der Wrapper für out/ref-Parameter: Der Aufrufer erstellt eine Box, die
// aufgerufene Methode schreibt den Wert (Value), danach liest der Aufrufer.
// Der Compiler desugart "out int x" zu diesem Wrapper — die VM bleibt
// unverändert (keine By-Ref-Semantik nötig).
namespace System
{
    public class OutRef<T>
    {
        private T value;

        public OutRef()
        {
        }

        /// <summary>Der aktuelle Wert der Box (lesen und schreiben).</summary>
        public T Value
        {
            get { return this.value; }
            set { this.value = value; }
        }
    }
}
