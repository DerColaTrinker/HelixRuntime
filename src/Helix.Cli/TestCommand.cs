using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix test" – kompiliert Quellcode im Test-Modus und führt die
/// Unit-Tests aus.
///
/// Tests sind statische Methoden mit dem [Test]-Attribut:
///   [Test]
///   public static void AddiertKorrekt() { Assert.Equal(4, Add(2, 2)); }
///
/// Der Compiler erzeugt einen Lauf, der jeden [Test]-Aufruf einzeln
/// ausführt (Fehler stoppen die übrigen nicht) und die Anzahl der
/// Fehlschläge als Exit-Code liefert (0 = alles bestanden).
///
/// Im Normal-Build ("helix build") werden [Test]-Member NICHT in das
/// Archiv kompiliert.
/// </summary>
public static class TestCommand
{
    public static int Run(CliArguments args)
    {
        string? pfad = args.Positional.Count > 0 ? args.Positional[0] : null;
        var quellen = new List<(string Relativ, string Voll)>();
        string basisVerzeichnis;

        if (pfad != null && File.Exists(pfad) && pfad.EndsWith(HelixFormat.SourceExtension, StringComparison.Ordinal))
        {
            // Einzelne Datei testen: die Datei selbst plus alle .hx-Dateien
            // im selben Verzeichnis (damit die getestete Klasse mitkommt).
            string ordner = Path.GetDirectoryName(Path.GetFullPath(pfad))!;
            basisVerzeichnis = ordner;
            foreach (string file in Directory.EnumerateFiles(ordner, "*" + HelixFormat.SourceExtension))
            {
                quellen.Add((Path.GetFileName(file), file));
            }
        }
        else
        {
            // Projektordner: src/ + tests/ (oder alle .hx ohne src/).
            string projektDir = pfad != null ? Path.GetFullPath(pfad) : Directory.GetCurrentDirectory();
            if (!Directory.Exists(projektDir))
            {
                Console.Error.WriteLine($"Fehler: Das Verzeichnis '{projektDir}' existiert nicht.");
                return 2;
            }
            basisVerzeichnis = projektDir;

            string srcDir = Path.Combine(projektDir, "src");
            string testsDir = Path.Combine(projektDir, "tests");
            bool quelleGefunden = false;

            if (Directory.Exists(srcDir))
            {
                foreach (string file in Directory.EnumerateFiles(srcDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    quellen.Add((Path.GetRelativePath(projektDir, file).Replace('\\', '/'), file));
                    quelleGefunden = true;
                }
            }
            if (Directory.Exists(testsDir))
            {
                foreach (string file in Directory.EnumerateFiles(testsDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    quellen.Add((Path.GetRelativePath(projektDir, file).Replace('\\', '/'), file));
                    quelleGefunden = true;
                }
            }
            if (!quelleGefunden)
            {
                // Konvention ohne src/: alle .hx-Dateien im Ordner.
                foreach (string file in Directory.EnumerateFiles(projektDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    string relativ = Path.GetRelativePath(projektDir, file).Replace('\\', '/');
                    if (relativ.StartsWith("bin/") || relativ.StartsWith("obj/") || relativ.StartsWith("libs/")) continue;
                    quellen.Add((relativ, file));
                    quelleGefunden = true;
                }
            }
            if (!quelleGefunden)
            {
                Console.Error.WriteLine("Fehler: Keine .hx-Dateien gefunden.");
                return 1;
            }
        }

        // Bibliotheken: die BCL enthält die Testklassen (System.UnitTest.*).
        var referenzen = new List<string>();
        referenzen.AddRange(args.OptionList("ref"));
        if (basisVerzeichnis != null)
        {
            referenzen.AddRange(ProjectLayout.CollectLibReferences(basisVerzeichnis));
        }
        string? bclPfad = BclLocator.Find(args.Option("bcl"), null);
        if (bclPfad == null)
        {
            Console.Error.WriteLine("Fehler: Basisklassenbibliothek (libs/core.lib.hxa) wurde nicht gefunden.");
            return 1;
        }
        referenzen.Add(bclPfad);

        var gesehen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        referenzen = referenzen.Where(r => gesehen.Add(Path.GetFullPath(r))).ToList();

        // Kompilieren (Test-Modus: Runner wird generiert, nichts wird gestrippt).
        string ausgabePfad = Path.Combine(basisVerzeichnis, "bin", "tests.hxa");
        Directory.CreateDirectory(Path.GetDirectoryName(ausgabePfad)!);
        var options = new CompilerOptions
        {
            SourceFiles = quellen.Select(q => q.Relativ).ToList(),
            ReferencePaths = referenzen,
            ArchiveName = "tests",
            OutputPath = ausgabePfad,
            IncludeSource = true,
            BaseDirectory = basisVerzeichnis,
            TestMode = true,
        };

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

        // Projekt-Bibliotheken nach bin/libs/ kopieren, damit die Laufzeit
        // sie findet (wie beim Build); die BCL kommt aus dem SDK.
        string libsOutDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(ausgabePfad))!, "libs");
        Directory.CreateDirectory(libsOutDir);
        foreach (string reference in referenzen)
        {
            if (Path.GetFullPath(reference) == Path.GetFullPath(bclPfad)) continue;
            if (!File.Exists(reference)) continue;
            string ziel = Path.Combine(libsOutDir, Path.GetFileName(reference));
            File.Copy(reference, ziel, overwrite: true);
        }

        // Ausführen: Exit-Code = Anzahl fehlgeschlagener Tests.
        var errors = new List<string>();
        var opened = new List<IDisposable>();
        try
        {
            var app = new ArchiveReader(ausgabePfad);
            string appDir = Path.GetDirectoryName(Path.GetFullPath(ausgabePfad)) ?? ".";
            string? bcl = BclLocator.Find(args.Option("bcl"), appDir);
            var set = ArchiveSetBuilder.Build(app, bcl, errors, opened);
            if (set == null)
            {
                foreach (string error in errors) Console.Error.WriteLine("Fehler: " + error);
                return 1;
            }
            var vm = new Helix.Runtime.VirtualMachine(set);
            var ergebnis = vm.RunProgram(app, args.AfterDoubleDash.ToArray());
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
