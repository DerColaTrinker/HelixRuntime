// Repräsentiert ein Package (in .NET: Assembly) – also eine kompilierte
// .hxa-Datei mit all ihren Typen und Membern.
//
// Zwei Wege, an ein Package zu kommen:
//   Package.Current()                      – das laufende Programm
//   Package.LoadPackage("pfad/lib.hxa")    – eine fremde Datei NUR zum
//                                            Inspizieren; sie wird NICHT
//                                            in die VM geladen und kann
//                                            den laufenden Kontext nicht
//                                            erweitern.
//
// Konvention: Feld 0 = internes Handle (von der VM gesetzt).
namespace System.Reflection
{
    public class Package
    {
        private int handle;

        // Lädt ein Package von der Festplatte, um seine Metadaten zu lesen.
        // Wirft eine IOException, wenn die Datei fehlt oder kein gültiges
        // Helix-Archiv ist.
        public static extern Package LoadPackage(string path);

        // Das Package der laufenden Anwendung.
        public static extern Package Current();

        // Name aus dem Manifest (z. B. "core" oder der App-Name).
        public extern string GetName();

        // Version aus dem Manifest (z. B. "1.0.0", "" wenn keine).
        public extern string GetVersion();

        // Pfad bzw. Anzeigename der Archiv-Quelle.
        public extern string GetPath();

        // Anzahl der Typen im Package.
        public extern int GetTypeCount();

        // Voll qualifizierter Name des Typs am Index (z. B. "Demo.Program").
        public extern string GetTypeName(int index);

        // TypeInfo zu einem voll qualifizierten Namen suchen;
        // null, wenn der Typ nicht im Package enthalten ist.
        public extern TypeInfo FindType(string fullName);

        // Alle Typen des Packages als Array (die BCL kann sich beim
        // Bootstrapen nicht selbst referenzieren, daher keine List<T>).
        public TypeInfo[] GetTypes()
        {
            // Compiler-generierte Display-Klassen (__Closure_N, erfassende
            // Lambdas) sind Implementierungsdetail — nicht auflisten.
            int sichtbar = 0;
            for (int i = 0; i < this.GetTypeCount(); i++)
            {
                if (!this.GetTypeName(i).StartsWith("__Closure_")) { sichtbar++; }
            }
            TypeInfo[] list = new TypeInfo[sichtbar];
            int target = 0;
            for (int i = 0; i < this.GetTypeCount(); i++)
            {
                string name = this.GetTypeName(i);
                if (name.StartsWith("__Closure_")) { continue; }
                list[target] = this.FindType(name);
                target++;
            }
            return list;
        }
    }
}
