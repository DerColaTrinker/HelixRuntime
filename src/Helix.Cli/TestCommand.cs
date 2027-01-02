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
/// Fehlschläge als Exit-Code liefert (0 = all passed).
///
/// Im Normal-Build ("helix build") werden [Test]-Member NICHT in das
/// Archiv kompiliert.
/// </summary>
public static class TestCommand
{
    public static int Run(CliArguments args)
    {
        string? path = args.Positional.Count > 0 ? args.Positional[0] : null;
        var sources = new List<(string Relativ, string Voll)>();
        string baseDirectory;

        if (path != null && File.Exists(path) && path.EndsWith(HelixFormat.SourceExtension, StringComparison.Ordinal))
        {
            // Einzelne Datei testen: die Datei selbst plus alle .hx-Dateien
            // im selben Verzeichnis (damit die getestete Klasse mitkommt).
            string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
            baseDirectory = folder;
            foreach (string file in Directory.EnumerateFiles(folder, "*" + HelixFormat.SourceExtension))
            {
                sources.Add((Path.GetFileName(file), file));
            }
        }
        else
        {
            // Projektordner: src/ + tests/ (oder alle .hx ohne src/).
            string projektDir = path != null ? Path.GetFullPath(path) : Directory.GetCurrentDirectory();
            if (!Directory.Exists(projektDir))
            {
                Console.Error.WriteLine($"Fehler: Das Verzeichnis '{projektDir}' existiert nicht.");
                return 2;
            }
            baseDirectory = projektDir;

            string srcDir = Path.Combine(projektDir, "src");
            string testsDir = Path.Combine(projektDir, "tests");
            bool sourceFound = false;

            if (Directory.Exists(srcDir))
            {
                foreach (string file in Directory.EnumerateFiles(srcDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    sources.Add((Path.GetRelativePath(projektDir, file).Replace('\\', '/'), file));
                    sourceFound = true;
                }
            }
            if (Directory.Exists(testsDir))
            {
                foreach (string file in Directory.EnumerateFiles(testsDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    sources.Add((Path.GetRelativePath(projektDir, file).Replace('\\', '/'), file));
                    sourceFound = true;
                }
            }
            // Die Tests/-Konvention (Großschreibung, z. B. bcl/Tests) gilt
            // ebenfalls — dort liegen die HCS-Unit-Tests des Projekts.
            string testsDirCapital = Path.Combine(projektDir, "Tests");
            if (Directory.Exists(testsDirCapital))
            {
                foreach (string file in Directory.EnumerateFiles(testsDirCapital, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    sources.Add((Path.GetRelativePath(projektDir, file).Replace('\\', '/'), file));
                    sourceFound = true;
                }
            }
            if (!sourceFound)
            {
                // Konvention ohne src/: alle .hx-Dateien im Ordner.
                foreach (string file in Directory.EnumerateFiles(projektDir, "*" + HelixFormat.SourceExtension, SearchOption.AllDirectories))
                {
                    string relativ = Path.GetRelativePath(projektDir, file).Replace('\\', '/');
                    if (relativ.StartsWith("bin/") || relativ.StartsWith("obj/") || relativ.StartsWith("libs/")) continue;
                    sources.Add((relativ, file));
                    sourceFound = true;
                }
            }
            if (!sourceFound)
            {
                Console.Error.WriteLine("Fehler: Keine .hx-Dateien gefunden.");
                return 1;
            }
        }

        // Bibliotheken: die BCL enthält die Testklassen (System.UnitTest.*).
        var references = new List<string>();
        references.AddRange(args.OptionList("ref"));
        if (baseDirectory != null)
        {
            references.AddRange(ProjectLayout.CollectLibReferences(baseDirectory));
        }
        string? bclPath = BclLocator.Find(args.Option("bcl"), null);
        if (bclPath == null)
        {
            Console.Error.WriteLine("Fehler: Basisklassenbibliothek (libs/core.lib.hxa) wurde nicht gefunden.");
            return 1;
        }
        references.Add(bclPath);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        references = references.Where(r => seen.Add(Path.GetFullPath(r))).ToList();

        // Kompilieren (Test-Modus: Runner wird generiert, nichts wird gestrippt).
        string outputPath = Path.Combine(baseDirectory, "bin", "tests.hxa");
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var options = new CompilerOptions
        {
            SourceFiles = sources.Select(q => q.Relativ).ToList(),
            ReferencePaths = references,
            ArchiveName = "tests",
            OutputPath = outputPath,
            IncludeSource = true,
            BaseDirectory = baseDirectory,
            TestMode = true,
        };

        var result = CompilerDriver.Compile(options);
        foreach (string line in result.Diagnostics.FormatAllWithSource(result.SourceTexts))
        {
            Console.WriteLine(line);
        }
        if (!result.Success)
        {
            Console.Error.WriteLine("Kompilierung failed.");
            return 1;
        }

        // Projekt-Bibliotheken nach bin/libs/ kopieren, damit die Laufzeit
        // sie findet (wie beim Build); die BCL kommt aus dem SDK.
        string libsOutDir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outputPath))!, "libs");
        Directory.CreateDirectory(libsOutDir);
        foreach (string reference in references)
        {
            if (Path.GetFullPath(reference) == Path.GetFullPath(bclPath)) continue;
            if (!File.Exists(reference)) continue;
            string target = Path.Combine(libsOutDir, Path.GetFileName(reference));
            File.Copy(reference, target, overwrite: true);
        }

        // Testlauf: erst die Testliste abrufen, dann jeden Test in einer
        // EIGENEN VM ausführen (Isolation) — mit optionalem [Timeout(ms)]
        // aus dem Attribut, das die CLI per .NET-Wait durchsetzt.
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

            // 1) Testliste abrufen (Modus "liste").
            string list;
            {
                var vm = new Helix.Runtime.VirtualMachine(set) { Out = new StringWriter() };
                vm.RunProgram(app, new[] { "liste" });
                list = ((StringWriter)vm.Out).ToString() ?? "";
            }

            var tests = new List<(int Index, string Name, long Timeout)>();
            var ignored = new List<(string Name, string Grund)>();
            foreach (string line in list.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var teile = line.Trim().Split(' ');
                if (teile[0] == "TEST" && teile.Length >= 4)
                {
                    // Format: "TEST <index> <name> <timeoutMs>" — der Name hat
                    // keine Leerzeichen, aber sicherheitshalber aus der Mitte
                    // zusammensetzen.
                    _ = long.TryParse(teile[^1], out long timeout);
                    tests.Add((int.Parse(teile[1]), string.Join(" ", teile[2..^1]), timeout));
                }
                else if (teile[0] == "IGNORED" && teile.Length >= 3)
                {
                    // "IGNORED <name> <grund...>" — der Grund darf Leerzeichen haben.
                    ignored.Add((teile[1], string.Join(" ", teile[2..])));
                }
            }

            if (tests.Count == 0 && ignored.Count == 0)
            {
                Console.WriteLine("Keine Tests gefunden.");
                return 0;
            }

            // 1b) --filter <muster>: nur Tests, deren Name das Muster enthält.
            string? filter = args.Option("filter");
            if (filter != null)
            {
                tests.RemoveAll(t => !t.Name.Contains(filter, StringComparison.Ordinal));
            }

            // Isolation: Jeder Test läuft in einer EIGENEN VM (Timeout-
            // Sicherheit, Crash-Isolation) — ein Hinweis, der vor
            // testübergreifendem statischen Zustand warnt.
            if (tests.Count > 0)
            {
                Console.WriteLine("Jeder Test läuft in einer eigenen VM — statischer Zustand wird nicht zwischen Tests geteilt.");
            }

            // 2) Ignorierte Tests melden.
            int skipped = 0;
            foreach (var (name, grund) in ignored)
            {
                if (filter != null && !name.Contains(filter, StringComparison.Ordinal)) { continue; }
                Console.WriteLine("  ⊘ " + name + " — skipped: " + grund);
                skipped++;
            }

            // 3) Jeden Test einzeln ausführen (frische VM pro Test).
            int passed = 0;
            int failed = 0;
            foreach (var (testIndex, name, timeout) in tests)
            {
                int exitCode = -1;
                var task = System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        var vm = new Helix.Runtime.VirtualMachine(
                            ArchiveSetBuilder.Build(new ArchiveReader(outputPath), bcl, errors, opened)!);
                        var result = vm.RunProgram(app, new[] { testIndex.ToString() });
                        exitCode = result.ExitCode;
                    }
                    catch
                    {
                        // Verwaiste Tasks nach Timeout: Fehler ignorieren.
                        exitCode = -1;
                    }
                });
                bool done = task.Wait(timeout > 0
                    ? TimeSpan.FromMilliseconds(timeout)
                    : System.Threading.Timeout.InfiniteTimeSpan);

                if (!done)
                {
                    Console.WriteLine("  ✗ " + name + " — Zeitüberschreitung (> " + timeout + " ms)");
                    failed++;
                }
                else if (exitCode == 0)
                {
                    passed++; // ✓-Zeile kam von der VM
                }
                else
                {
                    failed++; // ✗-Zeile kam von der VM
                }
            }

            // 4) Zusammenfassung (gleiche Form wie der TestRunner).
            Console.WriteLine("");
            if (skipped > 0)
            {
                Console.WriteLine(passed + " passed, " + failed + " failed, "
                    + skipped + " skipped (" + tests.Count + " gesamt).");
            }
            else
            {
                Console.WriteLine(passed + " passed, " + failed + " failed ("
                    + tests.Count + " gesamt).");
            }
            return failed;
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
