// Dateizugriff: Lesen, Schreiben, Existenzprüfung, Löschen.
// Die eigentlichen Dateioperationen sind Intrinsics der Runtime.
namespace System.IO
{
    public static class File
    {
        // Liest den gesamten Inhalt einer Textdatei.
        public static extern string ReadAllText(string path);

        // Schreibt Text in eine Datei (überschreibt vorhandene Dateien).
        public static extern void WriteAllText(string path, string content);

        // Liest alle Zeilen einer Textdatei.
        public static extern string[] ReadAllLines(string path);

        // Prüft, ob eine Datei existiert.
        public static extern bool Exists(string path);

        // Löscht eine Datei.
        public static extern void Delete(string path);
    }
}
