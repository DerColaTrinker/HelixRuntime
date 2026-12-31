// Brückenklasse für das primitive "string".
// Die VM liefert die rohen Zeichenketten-Operationen als Intrinsics
// (extern). Alles, was darauf aufbaut, steht hier in HCS.
// Das Schlüsselwort "string" (klein) bezeichnet den Primitiv; dieser Typ
// sorgt dafür, dass "s.Length", "s.Substring(...)" usw. normale Member sind.
namespace System
{
    public class String
    {
        // In HCS implementiert – braucht keine VM-Unterstützung:
        public static bool IsNullOrEmpty(string text)
        {
            return text == null || text.Length == 0;
        }

        // Rohe VM-Operationen (extern):
        public extern int Length { get; }

        // Zeichenweiser Zugriff: s[i] -> char.
        public extern char this[int index]
        {
            get;
        }

        public extern string Substring(int start);

        public extern string Substring(int start, int length);

        public extern string ToUpper();

        public extern string ToLower();

        public extern bool Contains(string value);

        public extern int IndexOf(string value);

        public extern string Replace(string oldValue, string newValue);

        public extern string Trim();

        public extern bool StartsWith(string value);

        public extern bool EndsWith(string value);

        public extern string[] Split(string separator);
    }
}
