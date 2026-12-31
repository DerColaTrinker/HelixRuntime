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
        private T[] daten;
        private int start;
        private int laenge;

        // Leere Sicht (Length = 0, jeder Indexzugriff bricht).
        public Span()
        {
            this.daten = null;
            this.start = 0;
            this.laenge = 0;
        }

        // Sicht über das gesamte Array (keine Kopie!).
        public Span(T[] array)
        {
            if (array == null) { throw new IndexOutOfRangeException("Span über null ist nicht erlaubt."); }
            this.daten = array;
            this.start = 0;
            this.laenge = array.Length;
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
            this.daten = array;
            this.start = start;
            this.laenge = length;
        }

        // Anzahl der Elemente in der Sicht.
        public int Length
        {
            get { return this.laenge; }
        }

        // Dereferenzierung: s[i] entspricht *(p + i) — bereichsgeprüft.
        public T this[int index]
        {
            get
            {
                this.PrüfeIndex(index);
                return this.daten[this.start + index];
            }
            set
            {
                this.PrüfeIndex(index);
                this.daten[this.start + index] = value;
            }
        }

        // Sicht auf den Rest ab "start" (entspricht p += start).
        public Span<T> Slice(int start)
        {
            return this.Slice(start, this.laenge - start);
        }

        // Sicht auf "length" Elemente ab "start" — die sichere Form der
        // Pointer-Arithmetik: Der Bereich wird geprüft, herauslaufen ist
        // unmöglich.
        public Span<T> Slice(int start, int length)
        {
            if (start < 0 || length < 0 || start + length > this.laenge)
            {
                throw new IndexOutOfRangeException(
                    "Slice [" + start + ", " + (start + length) + ") liegt außerhalb der Span (" + this.laenge + ").");
            }
            Span<T> sicht = new Span<T>();
            sicht.daten = this.daten;
            sicht.start = this.start + start;
            sicht.laenge = length;
            return sicht;
        }

        // Kopiert die Sicht in eine Ziel-Sicht (Ziel muss groß genug sein).
        public void CopyTo(Span<T> ziel)
        {
            if (ziel == null) { throw new IndexOutOfRangeException("CopyTo(null) ist nicht erlaubt."); }
            if (this.laenge > ziel.laenge)
            {
                throw new IndexOutOfRangeException(
                    "Die Quelle (" + this.laenge + ") passt nicht in das Ziel (" + ziel.laenge + ").");
            }
            for (int i = 0; i < this.laenge; i++)
            {
                ziel.daten[ziel.start + i] = this.daten[this.start + i];
            }
        }

        // Alle Elemente der Sicht auf "value" setzen.
        public void Fill(T value)
        {
            for (int i = 0; i < this.laenge; i++)
            {
                this.daten[this.start + i] = value;
            }
        }

        // Sucht ein Element (Wertvergleich für Primitives/Strings,
        // Referenzvergleich für Klassen); -1 wenn nicht gefunden.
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

        // Nur-lesende Sicht auf denselben Bereich (keine Kopie).
        public ReadOnlySpan<T> AlsNurLesen()
        {
            ReadOnlySpan<T> sicht = new ReadOnlySpan<T>();
            sicht.SetzeBasis(this.daten, this.start, this.laenge);
            return sicht;
        }

        private void PrüfeIndex(int index)
        {
            if (this.daten == null || index < 0 || index >= this.laenge)
            {
                throw new IndexOutOfRangeException(
                    "Index " + index + " liegt außerhalb der Span (" + this.laenge + ").");
            }
        }
    }
}
