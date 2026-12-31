using Helix.Compiler;

namespace Helix.Cli;

/// <summary>
/// "helix build" – kompiliert ein Projekt nach Konvention:
///   - Quellen: src/**\/*.hx (oder *.hx im Projektordner)
///   - Referenzen: --ref-Angaben + libs/*.lib.hxa + die BCL (implizit)
///   - Ausgabe: bin/<name>.hxa (Anwendung) oder bin/<name>.lib.hxa (--lib)
/// Referenzierte Bibliotheken werden nach bin/libs/ kopiert; mit --embed
/// stattdessen in das Archiv eingebettet.
/// </summary>
public static class BuildCommand
{
    public static int Run(CliArguments args)
    {
        string projectDir = args.Positional.Count > 0
            ? Path.GetFullPath(args.Positional[0])
            : Directory.GetCurrentDirectory();

        if (!Directory.Exists(projectDir))
        {
            Console.Error.WriteLine($"Fehler: Das Verzeichnis '{projectDir}' existiert nicht.");
            return 2;
        }

        bool asLibrary = args.HasFlag("lib");
        bool embed = args.HasFlag("embed");
        bool includeSource = !args.HasFlag("no-src");

        string archiveName = args.Option("name")
            ?? Path.GetFileName(projectDir.TrimEnd(Path.DirectorySeparatorChar));
        string outputPath = args.Option("out") ?? ProjectLayout.DefaultOutputPath(projectDir, archiveName, asLibrary);

        // ---- Quellen sammeln ----
        var sources = ProjectLayout.CollectSources(projectDir);
        if (sources.Count == 0)
        {
            Console.Error.WriteLine($"Fehler: Keine .hx-Quelldateien in '{projectDir}' gefunden.");
            return 1;
        }

        // ---- Referenzen sammeln ----
        var references = new List<string>();
        references.AddRange(args.OptionList("ref"));
        references.AddRange(ProjectLayout.CollectLibReferences(projectDir));

        string appDirectoryForBcl = asLibrary ? null : null; // BCL-Suche nicht projektabhängig
        string? bclPath = BclLocator.Find(args.Option("bcl"), null);

        if (args.HasFlag("no-bcl"))
        {
            // Bootstrapping: Beim Bauen der BCL selbst gibt es noch keine BCL.
            bclPath = null;
        }
        else if (bclPath == null)
        {
            Console.Error.WriteLine("Fehler: Basisklassenbibliothek (libs/core.lib.hxa) wurde nicht gefunden – bitte publish.sh/publish.cmd ausführen, --bcl angeben oder HELIX_BCL setzen.");
            return 1;
        }
        if (bclPath != null) references.Add(bclPath);

        // Duplikate entfernen (Reihenfolge bleibt erhalten).
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        references = references.Where(r => seen.Add(Path.GetFullPath(r))).ToList();

        var missing = references.Where(r => !File.Exists(r)).ToList();
        if (missing.Count > 0)
        {
            foreach (string m in missing)
            {
                Console.Error.WriteLine($"Fehler: Referenz '{m}' wurde nicht gefunden.");
            }
            return 1;
        }

        // ---- Kompilieren ----
        var options = new CompilerOptions
        {
            SourceFiles = sources.Select(s => s.RelativePath).ToList(),
            ReferencePaths = references,
            AsLibrary = asLibrary,
            ArchiveName = archiveName,
            OutputPath = outputPath,
            IncludeSource = includeSource,
            BaseDirectory = projectDir,
            // Die BCL gehört zur Toolchain und wird niemals eingebettet (sie
            // wird zur Laufzeit aus dem SDK-Verzeichnis geladen).
            EmbeddedLibPaths = embed
                ? references.Where(r => bclPath == null || Path.GetFullPath(r) != Path.GetFullPath(bclPath)).ToList()
                : new List<string>(),
        };

        var result = CompilerDriver.Compile(options);

        foreach (string line in result.Diagnostics.FormatAllWithSource(result.SourceTexts))
        {
            Console.WriteLine(line);
        }

        if (!result.Success)
        {
            Console.Error.WriteLine($"Kompilierung fehlgeschlagen ({result.Diagnostics.Items.Count(d => d.Severity == DiagnosticSeverity.Error)} Fehler).");
            return 1;
        }

        // ---- Referenzierte Bibliotheken bereitstellen ----
        if (!embed)
        {
            var zuKopieren = references
                .Where(r => bclPath == null || Path.GetFullPath(r) != Path.GetFullPath(bclPath))
                .ToList();
            if (zuKopieren.Count > 0)
            {
                string libsOutDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outputPath))!, "libs");
                Directory.CreateDirectory(libsOutDir);
                foreach (string reference in zuKopieren)
                {
                    string target = Path.Combine(libsOutDir, Path.GetFileName(reference));
                    File.Copy(reference, target, overwrite: true);
                }
            }
        }

        string kind = asLibrary ? "Bibliothek" : "Anwendung";
        Console.WriteLine($"{kind} '{archiveName}' erzeugt: {outputPath} ({result.TypeCount} Klassen)");
        return 0;
    }
}
