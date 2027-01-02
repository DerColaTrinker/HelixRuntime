using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix add" – installiert eine Bibliothek (.lib.hxa) in das Projekt.
/// Die Bibliothek wird beim Installieren bytecode-verifiziert (kein
/// manipuliertes/korruptes Archiv landet in libs/) und versioned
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

        string sourcePath = Path.GetFullPath(args.Positional[0]);
        string projectDir = Path.GetFullPath(args.Option("project") ?? Directory.GetCurrentDirectory());
        if (!File.Exists(sourcePath))
        {
            Console.Error.WriteLine($"Fehler: '{sourcePath}' wurde nicht gefunden.");
            return 1;
        }

        try
        {
            using var reader = new ArchiveReader(sourcePath);

            // Bytecode-Verifikation vor der Installation.
            var fehler = reader.VerifyAll();
            if (fehler.Count > 0)
            {
                Console.Error.WriteLine($"Die Bibliothek '{sourcePath}' besteht die Bytecode-Verifikation nicht:");
                foreach (string message in fehler)
                {
                    Console.Error.WriteLine("  " + message);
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
            string targetPath = Path.Combine(libsDir, name + "-" + version + HelixFormat.LibExtension);

            bool exists = File.Exists(targetPath);
            if (exists && !args.HasFlag("force"))
            {
                Console.WriteLine($"'{name}' {version} ist bereits installiert: {targetPath}");
                return 0;
            }
            File.Copy(sourcePath, targetPath, overwrite: true);
            Console.WriteLine(exists
                ? $"Bibliothek '{name}' {version} aktualisiert: {targetPath}"
                : $"Bibliothek '{name}' {version} installiert: {targetPath}");
            Console.WriteLine("(Der Build bindet alles aus libs/ automatisch ein.)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fehler: '{sourcePath}' ist keine gültige Bibliothek (.lib.hxa): {ex.Message}");
            return 1;
        }
    }
}
