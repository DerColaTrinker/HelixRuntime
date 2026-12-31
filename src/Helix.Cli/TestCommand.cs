using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix test" – kompiliert und führt Tests aus.
///
/// Konvention: Test-Quellcode liegt in tests/ (oder einem angegebenen Ordner).
/// Der Befehl kompiliert src/ + tests/ zusammen und führt die resultierende
/// Anwendung aus. Exit-Code 0 = alle Tests bestanden, 1 = fehlgeschlagen.
/// </summary>
public static class TestCommand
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

        string testsDir = Path.Combine(projectDir, "tests");
        if (!Directory.Exists(testsDir))
        {
            Console.Error.WriteLine("Fehler: Kein tests/-Ordner gefunden. Lege Tests in tests/*.hx ab.");
            return 2;
        }

        // Quellen sammeln: src/ (falls vorhanden) + tests/
        var quellen = new List<(string Relativ, string Voll)>();

        string srcDir = Path.Combine(projectDir, "src");
        if (Directory.Exists(srcDir))
        {
            foreach (string file in Directory.EnumerateFiles(srcDir, "*.hx", SearchOption.AllDirectories))
            {
                quellen.Add((Path.GetRelativePath(projectDir, file).Replace('\\', '/'), file));
            }
        }

        foreach (string file in Directory.EnumerateFiles(testsDir, "*.hx", SearchOption.AllDirectories))
        {
            quellen.Add((Path.GetRelativePath(projectDir, file).Replace('\\', '/'), file));
        }

        if (quellen.Count == 0)
        {
            Console.Error.WriteLine("Fehler: Keine .hx-Dateien in src/ oder tests/ gefunden.");
            return 1;
        }

        // Referenzen sammeln (wie beim Build).
        var referenzen = new List<string>();
        referenzen.AddRange(args.OptionList("ref"));
        referenzen.AddRange(ProjectLayout.CollectLibReferences(projectDir));
        string? bclPfad = BclLocator.Find(args.Option("bcl"), null);
        if (bclPfad != null) referenzen.Add(bclPfad);
        if (bclPfad == null && !args.HasFlag("no-bcl"))
        {
            Console.Error.WriteLine("Fehler: Basisklassenbibliothek (libs/core.lib.hxa) wurde nicht gefunden.");
            return 1;
        }

        var gesehen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        referenzen = referenzen.Where(r => gesehen.Add(Path.GetFullPath(r))).ToList();

        // Kompilieren.
        string outputPath = Path.Combine(projectDir, "bin", "tests.hxa");
        var options = new CompilerOptions
        {
            SourceFiles = quellen.Select(q => q.Relativ).ToList(),
            ReferencePaths = referenzen,
            ArchiveName = "Tests",
            OutputPath = outputPath,
            IncludeSource = true,
            BaseDirectory = projectDir,
        };

        Console.WriteLine("Kompiliere Tests...");
        var result = CompilerDriver.Compile(options);

        foreach (string line in result.Diagnostics.FormatAllWithSource(result.SourceTexts))
        {
            Console.WriteLine(line);
        }

        if (!result.Success)
        {
            Console.Error.WriteLine("Kompilierung fehlgeschlagen.");
            return 1;
        }

        // Ausführen.
        Console.WriteLine("Führe Tests aus...");
        Console.WriteLine();
        var errors = new List<string>();
        var opened = new List<IDisposable>();
        try
        {
            var app = new ArchiveReader(outputPath);
            string appDir = Path.GetDirectoryName(Path.GetFullPath(outputPath)) ?? ".";
            string? bcl = BclLocator.Find(args.Option("bcl"), appDir);
            var set = ArchiveSetBuilder.Build(app, bcl, errors, opened);
            if (set == null)
            {
                foreach (string error in errors) Console.Error.WriteLine("Fehler: " + error);
                return 1;
            }

            var vm = new Helix.Runtime.VirtualMachine(set);
            var ergebnis = vm.RunProgram(app, args.AfterDoubleDash.ToArray());

            Console.WriteLine();
            if (ergebnis.ExitCode == 0)
            {
                Console.WriteLine("Alle Tests bestanden. ✓");
                return 0;
            }
            Console.WriteLine($"Tests fehlgeschlagen (Exit-Code {ergebnis.ExitCode}). ✗");
            return ergebnis.ExitCode;
        }
        catch (InvalidDataException ex)
        {
            Console.Error.WriteLine("Fehler: " + ex.Message);
            return 1;
        }
        finally
        {
            foreach (var d in opened) d.Dispose();
        }
    }
}
