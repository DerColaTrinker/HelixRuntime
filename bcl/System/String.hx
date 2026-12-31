// Brückenklasse für das primitive "string".
//
// Die ROH-Operationen (Length, get_Item, Substring) sind VM-Intrinsics.
// Alle anderen Operationen sind in HCS implementiert und nutzen nur die
// Roh-Operationen — das zeigt, wie String-Verarbeitung funktioniert.
namespace System
{
    public class String
    {
        // In HCS implementiert – braucht keine VM-Unterstützung:
        public static bool IsNullOrEmpty(string text)
        {
            return text == null || text.Length == 0;
        }

        // Verkettet eine String-Liste mit einem Trennzeichen.
        public static string Join(string separator, string[] werte)
        {
            if (werte.Length == 0) { return ""; }
            string ergebnis = werte[0];
            for (int i = 1; i < werte.Length; i++)
            {
                ergebnis = ergebnis + separator + werte[i];
            }
            return ergebnis;
        }

        // Alle Zeichen als char[]-Kopie (für Span-Sichten auf Text).
        public char[] ToCharArray()
        {
            char[] zeichen = new char[this.Length];
            for (int i = 0; i < this.Length; i++)
            {
                zeichen[i] = this[i];
            }
            return zeichen;
        }

        // ---- Rohe VM-Operationen (Intrinsics bleiben) ----

        public extern int Length { get; }

        public extern char this[int index]
        {
            get;
        }

        public extern string Substring(int start);

        public extern string Substring(int start, int length);

        // ---- HCS-Operationen (über Roh-Operationen gebaut) ----

        public string ToUpper()
        {
            string ergebnis = "";
            for (int i = 0; i < this.Length; i++)
            {
                char c = this[i];
                if (c >= 'a' && c <= 'z')
                {
                    ergebnis = ergebnis + (char)(c - 32);
                }
                else
                {
                    ergebnis = ergebnis + c;
                }
            }
            return ergebnis;
        }

        public string ToLower()
        {
            string ergebnis = "";
            for (int i = 0; i < this.Length; i++)
            {
                char c = this[i];
                if (c >= 'A' && c <= 'Z')
                {
                    ergebnis = ergebnis + (char)(c + 32);
                }
                else
                {
                    ergebnis = ergebnis + c;
                }
            }
            return ergebnis;
        }

        public bool Contains(string value)
        {
            return this.IndexOf(value) >= 0;
        }

        public int IndexOf(string value)
        {
            for (int i = 0; i <= this.Length - value.Length; i++)
            {
                bool gefunden = true;
                for (int j = 0; j < value.Length; j++)
                {
                    if (this[i + j] != value[j])
                    {
                        gefunden = false;
                        break;
                    }
                }
                if (gefunden) { return i; }
            }
            return -1;
        }

        public string Replace(string oldValue, string newValue)
        {
            string ergebnis = "";
            int i = 0;
            while (i < this.Length)
            {
                bool gefunden = i + oldValue.Length <= this.Length;
                for (int j = 0; gefunden && j < oldValue.Length; j++)
                {
                    if (this[i + j] != oldValue[j]) { gefunden = false; }
                }
                if (gefunden)
                {
                    ergebnis = ergebnis + newValue;
                    i = i + oldValue.Length;
                }
                else
                {
                    ergebnis = ergebnis + this[i];
                    i = i + 1;
                }
            }
            return ergebnis;
        }

        public string Trim()
        {
            int start = 0;
            int ende = this.Length;
            while (start < ende && this[start] == ' ') { start++; }
            while (ende > start && this[ende - 1] == ' ') { ende--; }
            return this.Substring(start, ende - start);
        }

        public bool StartsWith(string value)
        {
            if (value.Length > this.Length) { return false; }
            for (int i = 0; i < value.Length; i++)
            {
                if (this[i] != value[i]) { return false; }
            }
            return true;
        }

        public bool EndsWith(string value)
        {
            if (value.Length > this.Length) { return false; }
            int versatz = this.Length - value.Length;
            for (int i = 0; i < value.Length; i++)
            {
                if (this[versatz + i] != value[i]) { return false; }
            }
            return true;
        }

        public string[] Split(string separator)
        {
            // Zuerst die Anzahl der Teile zählen.
            int teile = 1;
            int pos = 0;
            while (pos <= this.Length - separator.Length)
            {
                bool gefunden = true;
                for (int j = 0; j < separator.Length; j++)
                {
                    if (this[pos + j] != separator[j]) { gefunden = false; break; }
                }
                if (gefunden)
                {
                    teile++;
                    pos = pos + separator.Length;
                }
                else
                {
                    pos++;
                }
            }

            // Array füllen.
            string[] ergebnis = new string[teile];
            int index = 0;
            int start = 0;
            int such = 0;
            while (such <= this.Length - separator.Length)
            {
                bool gefunden = true;
                for (int j = 0; j < separator.Length; j++)
                {
                    if (this[such + j] != separator[j]) { gefunden = false; break; }
                }
                if (gefunden)
                {
                    ergebnis[index] = this.Substring(start, such - start);
                    index++;
                    such = such + separator.Length;
                    start = such;
                }
                else
                {
                    such++;
                }
            }
            ergebnis[index] = this.Substring(start, this.Length - start);
            return ergebnis;
        }

        // Ordinal-Vergleich: < 0 wenn kleiner, 0 wenn gleich, > 0 wenn größer.
        public int CompareTo(string other)
        {
            int min = this.Length < other.Length ? this.Length : other.Length;
            for (int i = 0; i < min; i++)
            {
                if (this[i] != other[i])
                {
                    return this[i] < other[i] ? -1 : 1;
                }
            }
            if (this.Length < other.Length) { return -1; }
            if (this.Length > other.Length) { return 1; }
            return 0;
        }
    }
}
