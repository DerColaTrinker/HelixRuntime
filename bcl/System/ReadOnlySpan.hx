// Nur-lesende Sicht auf einen Abschnitt eines Arrays. Gegenstück zu Span<T>
// ohne Schreibzugriff — ideal, um APIs "nur lesend" Daten geben zu lassen,
// ohne Kopien anzufertigen. Für Strings: erst ToCharArray(), dann die Sicht
// (HCS-Strings sind unveränderlich und nicht direkt als char[] einsehbar).
namespace System
{
    public class ReadOnlySpan<T>
    {
        private T[] daten;
        private int start;
        private int laenge;

        // Leere Sicht (Length = 0, jeder Indexzugriff bricht).
        public ReadOnlySpan()
        {
            this.daten = null;
            this.start = 0;
            this.laenge = 0;
        }

        // Sicht über das gesamte Array (keine Kopie!).
        public ReadOnlySpan(T[] array)
        {
            if (array == null) { throw new IndexOutOfRangeException("ReadOnlySpan über null ist nicht erlaubt."); }
            this.daten = array;
            this.start = 0;
            this.laenge = array.Length;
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
            this.daten = array;
            this.start = start;
            this.laenge = length;
        }

        // Anzahl der Elemente in der Sicht.
        public int Length
        {
            get { return this.laenge; }
        }

        // Nur lesend: s[i] entspricht *(p + i) — bereichsgeprüft.
        public T this[int index]
        {
            get
            {
                this.PrüfeIndex(index);
                return this.daten[this.start + index];
            }
        }

        // Sicht auf den Rest ab "start".
        public ReadOnlySpan<T> Slice(int start)
        {
            return this.Slice(start, this.laenge - start);
        }

        // Sicht auf "length" Elemente ab "start" — bereichsgeprüft.
        public ReadOnlySpan<T> Slice(int start, int length)
        {
            if (start < 0 || length < 0 || start + length > this.laenge)
            {
                throw new IndexOutOfRangeException(
                    "Slice [" + start + ", " + (start + length) + ") liegt außerhalb der ReadOnlySpan (" + this.laenge + ").");
            }
            ReadOnlySpan<T> sicht = new ReadOnlySpan<T>();
            sicht.daten = this.daten;
            sicht.start = this.start + start;
            sicht.laenge = length;
            return sicht;
        }

        // Sucht ein Element (Wertvergleich für Primitives/Strings); -1 wenn nicht gefunden.
        public int IndexOf(T value)
        {
            for (int i = 0; i < this.laenge; i++)
            {
                if (this.daten[this.start + i] == value) { return i; }
            }
            return -1;
        }

        // Kopie der Sicht als eigenständiges Array.
        public T[] ToArray()
        {
            T[] kopie = new T[this.laenge];
            for (int i = 0; i < this.laenge; i++)
            {
                kopie[i] = this.daten[this.start + i];
            }
            return kopie;
        }

        // Intern (für Span<T>.AlsNurLesen): Basis setzen.
        public void SetzeBasis(T[] array, int start, int length)
        {
            this.daten = array;
            this.start = start;
            this.laenge = length;
        }

        private void PrüfeIndex(int index)
        {
            if (this.daten == null || index < 0 || index >= this.laenge)
            {
                throw new IndexOutOfRangeException(
                    "Index " + index + " liegt außerhalb der ReadOnlySpan (" + this.laenge + ").");
            }
        }
    }
}
