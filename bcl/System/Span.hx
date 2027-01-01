// Eine sichere Sicht auf einen Abschnitt eines Arrays — "Pointer-Arithmetik
// ohne Pointer". Die Sicht hält (Array-Referenz, Start, Länge); alle Zugriffe
// sind bereichsgeprüft, Adressen sind nicht sichtbar. Der GC hält das
// Basis-Array am Leben, solange die Sicht existiert.
//
// Verglichen mit rohen Pointern (die HCS bewusst nicht hat):
//   &arr[i]   ->  new Span<int>(arr, i, arr.Length - i)
//   *p        ->  s[0]            (bounds-geprüft)
//   p += n    ->  s = s.Slice(n)
//   *p = x    ->  s[0] = x        (schreibt ins Basis-Array)
//
// Sichten dürfen in Feldern und Collections abgelegt werden (in .NET wäre
// dafür Memory<T> nötig — in Helix ist der GC überall verfolgend).
namespace System
{
    public class Span<T>
    {
        private T[] data;
        private int start;
        private int length;

        // Leere Sicht (Length = 0, jeder Indexzugriff bricht).
        public Span()
        {
            this.data = null;
            this.start = 0;
            this.length = 0;
        }

        // Sicht über das gesamte Array (keine Kopie!).
        public Span(T[] array)
        {
            if (array == null) { throw new IndexOutOfRangeException("Span über null ist nicht erlaubt."); }
            this.data = array;
            this.start = 0;
            this.length = array.Length;
        }

        // Sicht über einen Abschnitt des Arrays (keine Kopie!).
        public Span(T[] array, int start, int length)
        {
            if (array == null) { throw new IndexOutOfRangeException("Span über null ist nicht erlaubt."); }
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

        // Dereferenzierung: s[i] entspricht *(p + i) — bereichsgeprüft.
        public T this[int index]
        {
            get
            {
                this.CheckIndex(index);
                return this.data[this.start + index];
            }
            set
            {
                this.CheckIndex(index);
                this.data[this.start + index] = value;
            }
        }

        // Sicht auf den Rest ab "start" (entspricht p += start).
        public Span<T> Slice(int start)
        {
            return this.Slice(start, this.length - start);
        }

        // Sicht auf "length" Elemente ab "start" — die sichere Form der
        // Pointer-Arithmetik: Der Bereich wird geprüft, herauslaufen ist
        // unmöglich.
        public Span<T> Slice(int start, int length)
        {
            if (start < 0 || length < 0 || start + length > this.length)
            {
                throw new IndexOutOfRangeException(
                    "Slice [" + start + ", " + (start + length) + ") liegt außerhalb der Span (" + this.length + ").");
            }
            Span<T> sicht = new Span<T>();
            sicht.data = this.data;
            sicht.start = this.start + start;
            sicht.length = length;
            return sicht;
        }

        // Kopiert die Sicht in eine Ziel-Sicht (Ziel muss groß genug sein).
        public void CopyTo(Span<T> target)
        {
            if (target == null) { throw new IndexOutOfRangeException("CopyTo(null) ist nicht erlaubt."); }
            if (this.length > target.length)
            {
                throw new IndexOutOfRangeException(
                    "Die Quelle (" + this.length + ") passt nicht in das Ziel (" + target.length + ").");
            }
            for (int i = 0; i < this.length; i++)
            {
                target.data[target.start + i] = this.data[this.start + i];
            }
        }

        // Alle Elemente der Sicht auf "value" setzen.
        public void Fill(T value)
        {
            for (int i = 0; i < this.length; i++)
            {
                this.data[this.start + i] = value;
            }
        }

        // Sucht ein Element (Wertvergleich für Primitives/Strings,
        // Referenzvergleich für Klassen); -1 wenn nicht gefunden.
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

        // Nur-lesende Sicht auf denselben Bereich (keine Kopie).
        public ReadOnlySpan<T> AsReadOnly()
        {
            ReadOnlySpan<T> sicht = new ReadOnlySpan<T>();
            sicht.SetBase(this.data, this.start, this.length);
            return sicht;
        }

        private void CheckIndex(int index)
        {
            if (this.data == null || index < 0 || index >= this.length)
            {
                throw new IndexOutOfRangeException(
                    "Index " + index + " liegt außerhalb der Span (" + this.length + ").");
            }
        }
    }
}
