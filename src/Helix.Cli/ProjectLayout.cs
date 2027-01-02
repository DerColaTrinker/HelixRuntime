using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// Projekt-Konventionen des Build-Tools (statt einer Projektdatei):
///   <Projekt>/src/**\*.hx   – Quellcode (oder direkt *.hx im Projektordner)
///   <Projekt>/libs/*.lib.hxa – referenzierte Bibliotheken
///   <Projekt>/bin/          – Ausgabe
///   Ausgabename = Name des Projektordners (mit --name überschreibbar)
/// </summary>
public static class ProjectLayout
{
    /// <summary>
    /// Sammelt alle HCS-Quelldateien eines Projekts (mit relativen Pfaden).
    /// Ordner namens "Tests" werden übersprungen — dort liegen die HCS-
    /// Unit-Tests des Projekts (laufen per "helix test"), sie gehören
    /// nicht in die erzeugte Bibliothek/Anwendung.
    /// </summary>
    public static List<(string RelativePath, string FullPath)> CollectSources(string projectDir)
    {
        var result = new List<(string, string)>();
        string srcDir = Path.Combine(projectDir, "src");

        if (Directory.Exists(srcDir))
        {
            foreach (string file in Directory.EnumerateFiles(srcDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(projectDir, file).Replace('\\', '/');
                if (IstTestsPfad(relative)) continue;
                result.Add((relative, file));
            }
        }
        else
        {
            // Konvention ohne src/: alle .hx-Dateien im Projektordner (rekursiv),
            // Ausnahmeordner bin/ und obj/ und libs/ ausgeschlossen.
            foreach (string file in Directory.EnumerateFiles(projectDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(projectDir, file).Replace('\\', '/');
                if (relative.StartsWith("bin/", StringComparison.Ordinal) ||
                    relative.StartsWith("obj/", StringComparison.Ordinal) ||
                    relative.StartsWith("libs/", StringComparison.Ordinal) ||
                    IstTestsPfad(relative))
                {
                    continue;
                }
                result.Add((relative, file));
            }
        }

        result.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
        return result;
    }

    /// <summary>Ist der Pfad innerhalb eines Tests-Ordners ("Tests/…")?</summary>
    private static bool IstTestsPfad(string relativePath)
    {
        return relativePath.StartsWith("Tests/", StringComparison.Ordinal)
            || relativePath.Contains("/Tests/", StringComparison.Ordinal);
    }

    /// <summary>Alle Bibliotheken im libs/-Ordner des Projekts.</summary>
    public static List<string> CollectLibReferences(string projectDir)
    {
        var result = new List<string>();
        string libsDir = Path.Combine(projectDir, "libs");
        if (Directory.Exists(libsDir))
        {
            foreach (string file in Directory.EnumerateFiles(libsDir, "*" + HelixFormat.LibExtension))
            {
                result.Add(Path.GetFullPath(file));
            }
        }
        return result;
    }

    /// <summary>Standard-Ausgabepfad: bin/<name>.hxa bzw. bin/<name>.lib.hxa.</summary>
    public static string DefaultOutputPath(string projectDir, string name, bool asLibrary)
        => Path.Combine(projectDir, "bin", name + (asLibrary ? HelixFormat.LibExtension : HelixFormat.AppExtension));
}
