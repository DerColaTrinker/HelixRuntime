// Schreibt einen JsonValue-Baum als JSON-Text: Write liefert die kompakte
// Form, WriteIndented eine eingerückte Form mit zwei Leerzeichen je Ebene.
// Ganzzahlige Zahlen erscheinen ohne Nachkommastellen, Zeichenketten bekommen
// alle nötigen Escapes, NaN/Infinity werden abgelehnt (JSON kennt sie nicht).
namespace System.Json
{
    public static class JsonWriter
    {
        /// Schreibt den Baum kompakt (ohne Leerraum).
        public static string Write(JsonValue node)
        {
            StringBuilder sb = new StringBuilder();
            JsonWriter.WriteValue(sb, node, false, 0);
            return sb.ToString();
        }

        /// Schreibt den Baum eingerückt (zwei Leerzeichen je Ebene).
        public static string WriteIndented(JsonValue node)
        {
            StringBuilder sb = new StringBuilder();
            JsonWriter.WriteValue(sb, node, true, 0);
            return sb.ToString();
        }

        private static void WriteValue(StringBuilder sb, JsonValue node, bool indented, int level)
        {
            if (node is JsonNull) { sb.Append("null"); return; }
            if (node is JsonBool b) { sb.Append(b.Value ? "true" : "false"); return; }
            if (node is JsonNumber n) { JsonWriter.WriteNumber(sb, n.Value); return; }
            if (node is JsonString s) { JsonWriter.WriteString(sb, s.Value); return; }
            if (node is JsonArray a) { JsonWriter.WriteArray(sb, a, indented, level); return; }
            if (node is JsonObject o) { JsonWriter.WriteObject(sb, o, indented, level); return; }
            throw new InvalidOperationException("Unbekannter JSON-Knoten-Typ.");
        }

        private static void WriteNumber(StringBuilder sb, double number)
        {
            // NaN und ±Infinity sind in JSON nicht darstellbar (x - x ist
            // für beide ungleich 0, für endliche Zahlen immer gleich 0).
            if (number - number != 0)
            {
                throw new InvalidOperationException("NaN und Infinity können in JSON nicht dargestellt werden.");
            }
            if (number == Math.Floor(number) && Math.Abs(number) < 2147483648.0)
            {
                sb.Append((int)number);
                return;
            }
            if (number == Math.Floor(number) && Math.Abs(number) <= 9007199254740992.0)
            {
                sb.Append(((long)number).ToString());
                return;
            }
            sb.Append(number);
        }

        private static void WriteString(StringBuilder sb, string text)
        {
            sb.Append('"');
            for (int i = 0; i < text.Length; i = i + 1)
            {
                char c = text[i];
                if (c == '"') { sb.Append('\\'); sb.Append('"'); }
                else if (c == '\\') { sb.Append('\\'); sb.Append('\\'); }
                else if (c == '\n') { sb.Append('\\'); sb.Append('n'); }
                else if (c == '\r') { sb.Append('\\'); sb.Append('r'); }
                else if (c == '\t') { sb.Append('\\'); sb.Append('t'); }
                else if (c == (char)8) { sb.Append('\\'); sb.Append('b'); }
                else if (c == (char)12) { sb.Append('\\'); sb.Append('f'); }
                else if (c < ' ') { JsonWriter.WriteUnicodeEscape(sb, (int)c); }
                else { sb.Append(c); }
            }
            sb.Append('"');
        }

        // Schreibt \uXXXX mit vier Hex-Ziffern (Großbuchstaben, wie .NET).
        private static void WriteUnicodeEscape(StringBuilder sb, int value)
        {
            sb.Append('\\');
            sb.Append('u');
            for (int shift = 12; shift >= 0; shift = shift - 4)
            {
                int digit = (value >> shift) & 15;
                if (digit < 10) { sb.Append((char)('0' + digit)); }
                else { sb.Append((char)('A' + digit - 10)); }
            }
        }

        private static void WriteArray(StringBuilder sb, JsonArray array, bool indented, int level)
        {
            sb.Append('[');
            if (array.Count == 0) { sb.Append(']'); return; }
            for (int i = 0; i < array.Count; i = i + 1)
            {
                if (i > 0) { sb.Append(','); }
                if (indented)
                {
                    sb.Append('\n');
                    JsonWriter.WriteIndent(sb, level + 1);
                }
                JsonWriter.WriteValue(sb, array[i], indented, level + 1);
            }
            if (indented)
            {
                sb.Append('\n');
                JsonWriter.WriteIndent(sb, level);
            }
            sb.Append(']');
        }

        private static void WriteObject(StringBuilder sb, JsonObject obj, bool indented, int level)
        {
            sb.Append('{');
            if (obj.Count == 0) { sb.Append('}'); return; }
            bool first = true;
            foreach (string name in obj.Names())
            {
                if (!first) { sb.Append(','); }
                first = false;
                if (indented)
                {
                    sb.Append('\n');
                    JsonWriter.WriteIndent(sb, level + 1);
                }
                JsonWriter.WriteString(sb, name);
                sb.Append(':');
                if (indented) { sb.Append(' '); }
                JsonWriter.WriteValue(sb, obj[name], indented, level + 1);
            }
            if (indented)
            {
                sb.Append('\n');
                JsonWriter.WriteIndent(sb, level);
            }
            sb.Append('}');
        }

        private static void WriteIndent(StringBuilder sb, int level)
        {
            for (int i = 0; i < level; i = i + 1)
            {
                sb.Append("  ");
            }
        }
    }
}
