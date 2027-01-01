// Liest JSON-Text in einen JsonValue-Baum — rekursiver Abstieg, reines HCS
// (Zeichen für Zeichen über den String-Indexer). Ungültiges JSON wirft eine
// FormatException mit Positionsangabe; TryParse liefert stattdessen false.
namespace System.Json
{
    public class JsonReader
    {
        private string text;
        private int position;

        public JsonReader(string text)
        {
            this.text = text;
            this.position = 0;
        }

        /// Liest den gesamten Text als JSON-Baum.
        public static JsonValue Parse(string text)
        {
            JsonReader reader = new JsonReader(text);
            JsonValue value = reader.ParseValue();
            reader.SkipWhitespace();
            if (reader.position < reader.text.Length)
            {
                throw new FormatException("Nach dem JSON-Wert folgt weiterer Text an Position " + reader.position.ToString() + ".");
            }
            return value;
        }

        /// Wie Parse, liefert aber false statt einer Ausnahme.
        public static bool TryParse(string text, out JsonValue value)
        {
            try
            {
                value = JsonReader.Parse(text);
                return true;
            }
            catch (FormatException)
            {
                value = null;
                return false;
            }
        }

        // ---- Rekursiver Abstieg -------------------------------------------

        private JsonValue ParseValue()
        {
            this.SkipWhitespace();
            if (this.position >= this.text.Length)
            {
                throw new FormatException("Unerwartetes Ende des Textes — ein JSON-Wert fehlt.");
            }
            char c = this.text[this.position];
            if (c == '{') { return this.ParseObject(); }
            if (c == '[') { return this.ParseArray(); }
            if (c == '"') { return new JsonString(this.ParseString()); }
            if (c == 't') { return this.ParseLiteral("true", new JsonBool(true)); }
            if (c == 'f') { return this.ParseLiteral("false", new JsonBool(false)); }
            if (c == 'n') { return this.ParseLiteral("null", new JsonNull()); }
            return this.ParseNumber();
        }

        // Erwartet das Wort (true/false/null) an der aktuellen Position.
        private JsonValue ParseLiteral(string word, JsonValue node)
        {
            for (int i = 0; i < word.Length; i = i + 1)
            {
                if (this.position >= this.text.Length || this.text[this.position] != word[i])
                {
                    throw new FormatException("Ungültiges Literal an Position " + this.position.ToString() + ".");
                }
                this.position = this.position + 1;
            }
            return node;
        }

        private JsonObject ParseObject()
        {
            this.position = this.position + 1; // {
            JsonObject obj = new JsonObject();
            this.SkipWhitespace();
            if (this.position < this.text.Length && this.text[this.position] == '}')
            {
                this.position = this.position + 1;
                return obj;
            }
            bool more = true;
            while (more)
            {
                this.SkipWhitespace();
                if (this.position >= this.text.Length || this.text[this.position] != '"')
                {
                    throw new FormatException("Ein Member-Name in Anführungszeichen wird erwartet an Position " + this.position.ToString() + ".");
                }
                string name = this.ParseString();
                this.SkipWhitespace();
                if (this.position >= this.text.Length || this.text[this.position] != ':')
                {
                    throw new FormatException("':' wird nach dem Member-Namen erwartet an Position " + this.position.ToString() + ".");
                }
                this.position = this.position + 1;
                JsonValue value = this.ParseValue();
                obj[name] = value;
                this.SkipWhitespace();
                if (this.position >= this.text.Length)
                {
                    throw new FormatException("Unerwartetes Ende — '}' fehlt.");
                }
                char c = this.text[this.position];
                if (c == ',')
                {
                    this.position = this.position + 1;
                }
                else if (c == '}')
                {
                    this.position = this.position + 1;
                    more = false;
                }
                else
                {
                    throw new FormatException("',' oder '}' wird erwartet an Position " + this.position.ToString() + ".");
                }
            }
            return obj;
        }

        private JsonArray ParseArray()
        {
            this.position = this.position + 1; // [
            JsonArray array = new JsonArray();
            this.SkipWhitespace();
            if (this.position < this.text.Length && this.text[this.position] == ']')
            {
                this.position = this.position + 1;
                return array;
            }
            bool more = true;
            while (more)
            {
                JsonValue value = this.ParseValue();
                array.Add(value);
                this.SkipWhitespace();
                if (this.position >= this.text.Length)
                {
                    throw new FormatException("Unerwartetes Ende — ']' fehlt.");
                }
                char c = this.text[this.position];
                if (c == ',')
                {
                    this.position = this.position + 1;
                }
                else if (c == ']')
                {
                    this.position = this.position + 1;
                    more = false;
                }
                else
                {
                    throw new FormatException("',' oder ']' wird erwartet an Position " + this.position.ToString() + ".");
                }
            }
            return array;
        }

        // Liest eine Zeichenkette (das öffnende " wird hier übersprungen).
        private string ParseString()
        {
            this.position = this.position + 1;
            StringBuilder sb = new StringBuilder();
            while (this.position < this.text.Length)
            {
                char c = this.text[this.position];
                this.position = this.position + 1;
                if (c == '"')
                {
                    return sb.ToString();
                }
                if (c == '\\')
                {
                    this.ParseEscape(sb);
                }
                else
                {
                    sb.Append(c);
                }
            }
            throw new FormatException("Unerwartetes Ende — schließendes Anführungszeichen fehlt.");
        }

        // Liest eine Escape-Sequenz (der Backslash ist bereits konsumiert).
        private void ParseEscape(StringBuilder sb)
        {
            if (this.position >= this.text.Length)
            {
                throw new FormatException("Unerwartetes Ende nach einem Backslash.");
            }
            char esc = this.text[this.position];
            this.position = this.position + 1;
            if (esc == '"') { sb.Append('"'); }
            else if (esc == '\\') { sb.Append('\\'); }
            else if (esc == '/') { sb.Append('/'); }
            else if (esc == 'n') { sb.Append('\n'); }
            else if (esc == 'r') { sb.Append('\r'); }
            else if (esc == 't') { sb.Append('\t'); }
            else if (esc == 'b') { sb.Append((char)8); }
            else if (esc == 'f') { sb.Append((char)12); }
            else if (esc == 'u') { sb.Append(this.ParseUnicodeEscape()); }
            else
            {
                throw new FormatException("Unbekannte Escape-Sequenz an Position " + (this.position - 1).ToString() + ".");
            }
        }

        // Liest die vier Hex-Ziffern einer Unicode-Escape-Sequenz.
        private char ParseUnicodeEscape()
        {
            int value = 0;
            for (int i = 0; i < 4; i = i + 1)
            {
                if (this.position >= this.text.Length)
                {
                    throw new FormatException("Unerwartetes Ende in einer Unicode-Escape-Sequenz.");
                }
                char c = this.text[this.position];
                this.position = this.position + 1;
                int digit = 0;
                if (c >= '0' && c <= '9') { digit = c - '0'; }
                else if (c >= 'a' && c <= 'f') { digit = c - 'a' + 10; }
                else if (c >= 'A' && c <= 'F') { digit = c - 'A' + 10; }
                else
                {
                    throw new FormatException("Ungültige Hex-Ziffer in einer Unicode-Escape-Sequenz an Position " + (this.position - 1).ToString() + ".");
                }
                value = value * 16 + digit;
            }
            return (char)value;
        }

        private JsonValue ParseNumber()
        {
            int start = this.position;
            if (this.position < this.text.Length && this.text[this.position] == '-')
            {
                this.position = this.position + 1;
            }
            int digits = 0;
            while (this.position < this.text.Length && Char.IsDigit(this.text[this.position]))
            {
                this.position = this.position + 1;
                digits = digits + 1;
            }
            if (this.position < this.text.Length && this.text[this.position] == '.')
            {
                this.position = this.position + 1;
                while (this.position < this.text.Length && Char.IsDigit(this.text[this.position]))
                {
                    this.position = this.position + 1;
                }
            }
            if (this.position < this.text.Length && (this.text[this.position] == 'e' || this.text[this.position] == 'E'))
            {
                this.position = this.position + 1;
                if (this.position < this.text.Length && (this.text[this.position] == '+' || this.text[this.position] == '-'))
                {
                    this.position = this.position + 1;
                }
                while (this.position < this.text.Length && Char.IsDigit(this.text[this.position]))
                {
                    this.position = this.position + 1;
                }
            }
            if (digits == 0)
            {
                throw new FormatException("Eine Zahl wird erwartet an Position " + start.ToString() + ".");
            }
            string numberText = this.text.Substring(start, this.position - start);
            return new JsonNumber(Double.Parse(numberText));
        }

        private void SkipWhitespace()
        {
            while (this.position < this.text.Length)
            {
                char c = this.text[this.position];
                if (c == ' ' || c == '\t' || c == '\n' || c == '\r')
                {
                    this.position = this.position + 1;
                }
                else
                {
                    return;
                }
            }
        }
    }
}
