// Nur-lesende Sicht auf einen Abschnitt eines Arrays. Gegenstück zu Span<T>
// ohne Schreibzugriff — ideal, um APIs "nur lesend" Daten geben zu lassen,
// ohne Kopien anzufertigen. Für Strings: erst ToCharArray(), dann die Sicht
// (HCS-Strings sind unveränderlich und nicht direkt als char[] einsehbar).
namespace System
{
    public class ReadOnlySpan<T>
    {
        private T[] data;
        private int start;
        private int length;

        // Leere Sicht (Length = 0, jeder Indexzugriff bricht).
        public ReadOnlySpan()
        {
            this.data = null;
            this.start = 0;
            this.length = 0;
        }

        // Sicht über das gesamte Array (keine Kopie!).
        public ReadOnlySpan(T[] array)
        {
            if (array == null) { throw new IndexOutOfRangeException("ReadOnlySpan über null ist nicht erlaubt."); }
            this.data = array;
            this.start = 0;
            this.length = array.Length;
        }

        // Sicht über einen Abschnitt des Arrays (keine Kopie!).
        public ReadOnlySpan(T[] array, int start, int length)
        {
            if (array == null) { throw new IndexOutOfRangeException("ReadOnlySpan über null ist nicht erlaubt."); }
            if (start < 0 || length < 0 || start + length > array.Length)
            {
                throw new IndexOutOfRangeException(
                    "Der Bereich [" + start + ", " + (start + length) + ") liegt außerhalb des Arrays (" + array.Length + ").");
            }
            this.data = array;
            this.start = start;
            this.length = length;
        }

        // Anzahl der Elemente in der Sicht.
        public int Length
        {
            get { return this.length; }
        }

        // Nur lesend: s[i] entspricht *(p + i) — bereichsgeprüft.
        public T this[int index]
        {
            get
            {
                this.CheckIndex(index);
                return this.data[this.start + index];
            }
        }

        // Sicht auf den Rest ab "start".
        public ReadOnlySpan<T> Slice(int start)
        {
            return this.Slice(start, this.length - start);
        }

        // Sicht auf "length" Elemente ab "start" — bereichsgeprüft.
        public ReadOnlySpan<T> Slice(int start, int length)
        {
            if (start < 0 || length < 0 || start + length > this.length)
            {
                throw new IndexOutOfRangeException(
                    "Slice [" + start + ", " + (start + length) + ") liegt außerhalb der ReadOnlySpan (" + this.length + ").");
            }
            ReadOnlySpan<T> sicht = new ReadOnlySpan<T>();
            sicht.data = this.data;
            sicht.start = this.start + start;
            sicht.length = length;
            return sicht;
        }

        // Sucht ein Element (Wertvergleich für Primitives/Strings); -1 wenn nicht gefunden.
        public int IndexOf(T value)
        {
            for (int i = 0; i < this.length; i++)
            {
                if (this.data[this.start + i] == value) { return i; }
            }
            return -1;
        }

        // Kopie der Sicht als eigenständiges Array.
        public T[] ToArray()
        {
            T[] kopie = new T[this.length];
            for (int i = 0; i < this.length; i++)
            {
                kopie[i] = this.data[this.start + i];
            }
            return kopie;
        }

        // Intern (für Span<T>.AsReadOnly): Basis setzen.
        public void SetBase(T[] array, int start, int length)
        {
            this.data = array;
            this.start = start;
            this.length = length;
        }

        private void CheckIndex(int index)
        {
            if (this.data == null || index < 0 || index >= this.length)
            {
                throw new IndexOutOfRangeException(
                    "Index " + index + " liegt außerhalb der ReadOnlySpan (" + this.length + ").");
            }
        }
    }
}
