using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// "helix new" – legt ein neues Projekt an:
///   <name>/src/Main.hx  (Anwendung) bzw. <name>/src/<Name>.hx (Bibliothek)
/// Die Vorlage enthält deutsche Kommentare, damit man direkt etwas lernen kann.
/// </summary>
public static class NewCommand
{
    public static int Run(CliArguments args)
    {
        if (args.Positional.Count == 0)
        {
            Console.Error.WriteLine("Verwendung: helix new <name> [--lib]");
            return 2;
        }

        string projectName = args.Positional[0];
        bool asLibrary = args.HasFlag("lib");
        string projectDir = Path.GetFullPath(projectName);

        if (Directory.Exists(projectDir))
        {
            Console.Error.WriteLine($"Fehler: Das Verzeichnis '{projectDir}' existiert bereits.");
            return 1;
        }

        string srcDir = Path.Combine(projectDir, "src");
        Directory.CreateDirectory(srcDir);

        string mainFile = asLibrary
            ? Path.Combine(srcDir, SanitizeFileName(projectName) + HelixFormat.SourceExtension)
            : Path.Combine(srcDir, "Main" + HelixFormat.SourceExtension);

        string content = asLibrary ? LibraryTemplate(SanitizeFileName(projectName)) : AppTemplate(projectName);
        File.WriteAllText(mainFile, content);

        Console.WriteLine($"Projekt '{projectName}' angelegt.");
        Console.WriteLine($"  {mainFile}");
        Console.WriteLine();
        Console.WriteLine("Nächste Schritte:");
        Console.WriteLine($"  cd {projectName}");
        Console.WriteLine("  helix build");
        Console.WriteLine(asLibrary
            ? "  Die erzeugte .lib.hxa kannst du in anderen Projekten unter libs/ ablegen."
            : "  helix run bin/" + SanitizeFileName(projectName) + ".hxa");
        return 0;
    }

    private static string AppTemplate(string projectName)
    {
        string ns = SanitizeNamespace(projectName);
        return $@"// {projectName} – Einstiegspunkt des Programms.
// Kompilieren mit: helix build
// Ausführen mit:   helix run bin/{SanitizeFileName(projectName)}.hxa

using System;

namespace {ns}
{{
    public class Program
    {{
        // Main ist der Einstiegspunkt – hier beginnt die Ausführung.
        public static void Main()
        {{
            Console.WriteLine(""Hallo, Helix!"");
        }}
    }}
}}
";
    }

    private static string LibraryTemplate(string className)
    {
        return $@"// Bibliotheksvorlage – wird mit 'helix build --lib' zu einer .lib.hxa.
// Andere Projekte referenzieren sie über den libs/-Ordner.

namespace MeineBibliothek
{{
    public class {className}
    {{
        public string Begruesse(string name)
        {{
            return ""Hallo "" + name + ""!"";
        }}
    }}
}}
";
    }

    private static string SanitizeFileName(string name)
    {
        var chars = name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray();
        return new string(chars);
    }

    private static string SanitizeNamespace(string name) => SanitizeFileName(name);
}
