// Hilfsfunktionen für Dateipfade — plattformkorrekt (das Trennzeichen
// kommt aus der Runtime: '/' auf Linux/macOS, '\\' auf Windows).
namespace System.IO
{
    public static class Path
    {
        /// Verbindet zwei Pfadelemente mit dem Plattform-Trennzeichen.
        public static extern string Combine(string a, string b);

        /// Verbindet drei Pfadelemente.
        public static string Combine(string a, string b, string c)
        {
            return Path.Combine(Path.Combine(a, b), c);
        }

        /// Der Dateiname mit Erweiterung ("daten/ordner/x.txt" -> "x.txt").
        public static extern string GetFileName(string path);

        /// Die Erweiterung inklusive Punkt ("x.txt" -> ".txt"; "" wenn keine).
        public static extern string GetExtension(string path);

        /// Der Verzeichnisanteil ("daten/ordner/x.txt" -> "daten/ordner").
        public static extern string GetDirectoryName(string path);
    }
}
