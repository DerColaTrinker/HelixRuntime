// Verzeichniszugriff: Existenzprüfung, Erstellen, Auflisten.
// Die eigentlichen Verzeichnisoperationen sind Intrinsics der Runtime.
namespace System.IO
{
    public static class Directory
    {
        // Prüft, ob ein Verzeichnis existiert.
        public static extern bool Exists(string path);

        // Erstellt ein Verzeichnis (inkl. übergeordnete Ordner).
        public static extern void CreateDirectory(string path);

        // Liefert alle Dateinamen (ohne Pfad) im Verzeichnis.
        public static extern string[] GetFiles(string path);

        // Liefert alle Unterverzeichnisnamen (ohne Pfad).
        public static extern string[] GetDirectories(string path);

        // Löscht ein Verzeichnis (inkl. Inhalt).
        public static extern void Delete(string path);
    }
}
