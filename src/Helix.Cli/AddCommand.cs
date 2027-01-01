using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix add" – installiert eine Bibliothek (.lib.hxa) in das Projekt.
/// Die Bibliothek wird beim Installieren bytecode-verifiziert (kein
/// manipuliertes/korruptes Archiv landet in libs/) und versioniert
/// abgelegt: libs/&lt;name&gt;-&lt;version&gt;.lib.hxa. Der Build bindet alles
/// aus libs/ automatisch ein.
/// </summary>
public static class AddCommand
{
    public static int Run(CliArguments args)
    {
        if (args.Positional.Count < 1)
        {
            Console.Error.WriteLine("Verwendung: helix add <bibliothek.lib.hxa> [--project <verzeichnis>] [--force]");
            return 2;
        }

        string quellPfad = Path.GetFullPath(args.Positional[0]);
        string projectDir = Path.GetFullPath(args.Option("project") ?? Directory.GetCurrentDirectory());
        if (!File.Exists(quellPfad))
        {
            Console.Error.WriteLine($"Fehler: '{quellPfad}' wurde nicht gefunden.");
            return 1;
        }

        try
        {
            using var reader = new ArchiveReader(quellPfad);

            // Bytecode-Verifikation vor der Installation.
            var fehler = reader.VerifyAll();
            if (fehler.Count > 0)
            {
                Console.Error.WriteLine($"Die Bibliothek '{quellPfad}' besteht die Bytecode-Verifikation nicht:");
                foreach (string meldung in fehler)
                {
                    Console.Error.WriteLine("  " + meldung);
                }
                return 1;
            }

            // Name + Version aus dem Manifest der Bibliothek.
            var manifest = reader.Manifest;
            string name = manifest.Name;
            string version = manifest.Version;
            if (name.Length == 0)
            {
                Console.Error.WriteLine("Fehler: Die Bibliothek hat keinen Namen im Manifest.");
                return 1;
            }

            string libsDir = Path.Combine(projectDir, "libs");
            Directory.CreateDirectory(libsDir);
            string zielPfad = Path.Combine(libsDir, name + "-" + version + HelixFormat.LibExtension);

            bool existiert = File.Exists(zielPfad);
            if (existiert && !args.HasFlag("force"))
            {
                Console.WriteLine($"'{name}' {version} ist bereits installiert: {zielPfad}");
                return 0;
            }
            File.Copy(quellPfad, zielPfad, overwrite: true);
            Console.WriteLine(existiert
                ? $"Bibliothek '{name}' {version} aktualisiert: {zielPfad}"
                : $"Bibliothek '{name}' {version} installiert: {zielPfad}");
            Console.WriteLine("(Der Build bindet alles aus libs/ automatisch ein.)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fehler: '{quellPfad}' ist keine gültige Bibliothek (.lib.hxa): {ex.Message}");
            return 1;
        }
    }
}
