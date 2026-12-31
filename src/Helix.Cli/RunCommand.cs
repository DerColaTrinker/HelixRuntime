using Helix.Common;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix run" – führt ein .hxa-Archiv aus.
/// Wird statt einer Archivdatei ein Projektordner angegeben (oder gar nichts),
/// wird zunächst gebaut und dann das frisch erzeugte Archiv ausgeführt.
/// </summary>
public static class RunCommand
{
    public static int Run(CliArguments args)
    {
        string? path = args.Positional.Count > 0 ? args.Positional[0] : null;
        string? archivePath = null;

        if (path == null)
        {
            archivePath = FindNewestAppArchive(Directory.GetCurrentDirectory());
            if (archivePath == null)
            {
                Console.Error.WriteLine("Fehler: Kein .hxa-Archiv gefunden. Erst 'helix build' ausführen oder einen Pfad angeben.");
                return 2;
            }
        }
        else if (Directory.Exists(path))
        {
            // Komfort: Projektordner -> build + run
            int buildResult = BuildCommand.Run(new CliArguments { Command = "build", Positional = { path } });
            if (buildResult != 0) return buildResult;
            archivePath = FindNewestAppArchive(path);
            if (archivePath == null)
            {
                Console.Error.WriteLine("Fehler: Nach dem Build wurde kein Archiv in bin/ gefunden.");
                return 1;
            }
        }
        else if (File.Exists(path))
        {
            if (path.EndsWith(HelixFormat.LibExtension, StringComparison.Ordinal))
            {
                Console.Error.WriteLine($"Fehler: '{path}' ist eine Bibliothek (*.lib.hxa) und kann nicht ausgeführt werden.");
                return 1;
            }
            archivePath = path;
        }
        else
        {
            Console.Error.WriteLine($"Fehler: '{path}' wurde nicht gefunden.");
            return 2;
        }

        return ExecuteArchive(archivePath, args.AfterDoubleDash.ToArray(), args.Option("bcl"));
    }

    /// <summary>Führt ein Archiv aus (auch von DebugCommand benutzt).</summary>
    public static int ExecuteArchive(string archivePath, string[] programArgs, string? bclOption)
    {
        var errors = new List<string>();
        var opened = new List<IDisposable>();
        try
        {
            var app = new ArchiveReader(archivePath);
            string appDirectory = Path.GetDirectoryName(Path.GetFullPath(archivePath));
            string? bclPath = BclLocator.Find(bclOption, appDirectory);

            var set = ArchiveSetBuilder.Build(app, bclPath, errors, opened);
            if (set == null)
            {
                foreach (string error in errors) Console.Error.WriteLine("Fehler: " + error);
                return 1;
            }

            var vm = new VirtualMachine(set);
            var result = vm.RunProgram(app, programArgs);
            return result.ExitCode;
        }
        catch (InvalidDataException ex)
        {
            Console.Error.WriteLine("Fehler: " + ex.Message);
            return 1;
        }
        finally
        {
            foreach (var disposable in opened) disposable.Dispose();
        }
    }

    /// <summary>Neuestes Anwendungsarchiv in bin/ eines Projektordners.</summary>
    private static string? FindNewestAppArchive(string projectDir)
    {
        string binDir = Path.Combine(projectDir, "bin");
        if (!Directory.Exists(binDir)) return null;

        var candidates = Directory.EnumerateFiles(binDir, "*" + HelixFormat.AppExtension)
            .Where(f => !f.EndsWith(HelixFormat.LibExtension, StringComparison.Ordinal))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();
        return candidates.FirstOrDefault();
    }
}
