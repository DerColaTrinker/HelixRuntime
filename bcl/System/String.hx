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
        public static string Join(string separator, string[] values)
        {
            if (values.Length == 0) { return ""; }
            string result = values[0];
            for (int i = 1; i < values.Length; i++)
            {
                result = result + separator + values[i];
            }
            return result;
        }

        // Alle Zeichen als char[]-Kopie (für Span-Sichten auf Text).
        public char[] ToCharArray()
        {
            char[] character = new char[this.Length];
            for (int i = 0; i < this.Length; i++)
            {
                character[i] = this[i];
            }
            return character;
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
            string result = "";
            for (int i = 0; i < this.Length; i++)
            {
                char c = this[i];
                if (c >= 'a' && c <= 'z')
                {
                    result = result + (char)(c - 32);
                }
                else
                {
                    result = result + c;
                }
            }
            return result;
        }

        public string ToLower()
        {
            string result = "";
            for (int i = 0; i < this.Length; i++)
            {
                char c = this[i];
                if (c >= 'A' && c <= 'Z')
                {
                    result = result + (char)(c + 32);
                }
                else
                {
                    result = result + c;
                }
            }
            return result;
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
            string result = "";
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
                    result = result + newValue;
                    i = i + oldValue.Length;
                }
                else
                {
                    result = result + this[i];
                    i = i + 1;
                }
            }
            return result;
        }

        public string Trim()
        {
            int start = 0;
            int ende = this.Length;
            while (start < ende && IstLeerraum(this[start])) { start++; }
            while (ende > start && IstLeerraum(this[ende - 1])) { ende--; }
            return this.Substring(start, ende - start);
        }

        // Leerraum wie in .NET: Leerzeichen, Tab, Zeilenumbruch, Wagenrücklauf.
        private static bool IstLeerraum(char zeichen)
        {
            return zeichen == ' ' || zeichen == '\t' || zeichen == '\n' || zeichen == '\r';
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
            string[] result = new string[teile];
            int index = 0;
            int start = 0;
            int search = 0;
            while (search <= this.Length - separator.Length)
            {
                bool gefunden = true;
                for (int j = 0; j < separator.Length; j++)
                {
                    if (this[search + j] != separator[j]) { gefunden = false; break; }
                }
                if (gefunden)
                {
                    result[index] = this.Substring(start, search - start);
                    index++;
                    search = search + separator.Length;
                    start = search;
                }
                else
                {
                    search++;
                }
            }
            result[index] = this.Substring(start, this.Length - start);
            return result;
        }

        /// <summary>Rechtsbündig mit Leerzeichen auf totalWidth auffüllen.</summary>
        public string PadLeft(int totalWidth)
        {
            return this.PadLeft(totalWidth, ' ');
        }

        /// <summary>Rechtsbündig mit einem Füllzeichen auf totalWidth auffüllen.</summary>
        public string PadLeft(int totalWidth, char fillCharacter)
        {
            if (this.Length >= totalWidth) { return this; }
            StringBuilder sb = new StringBuilder();
            for (int i = this.Length; i < totalWidth; i++) { sb.Append(fillCharacter); }
            sb.Append(this);
            return sb.ToString();
        }

        /// <summary>Linksbündig mit Leerzeichen auf totalWidth auffüllen.</summary>
        public string PadRight(int totalWidth)
        {
            return this.PadRight(totalWidth, ' ');
        }

        /// <summary>Linksbündig mit einem Füllzeichen auf totalWidth auffüllen.</summary>
        public string PadRight(int totalWidth, char fillCharacter)
        {
            if (this.Length >= totalWidth) { return this; }
            StringBuilder sb = new StringBuilder();
            sb.Append(this);
            for (int i = this.Length; i < totalWidth; i++) { sb.Append(fillCharacter); }
            return sb.ToString();
        }

        /// <summary>Die Zeichenkette rückwärts.</summary>
        public string Reverse()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = this.Length - 1; i >= 0; i--) { sb.Append(this[i]); }
            return sb.ToString();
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
