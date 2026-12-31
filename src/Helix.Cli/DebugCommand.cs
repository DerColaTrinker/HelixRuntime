using Helix.Common;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// "helix debug" – startet das Programm im interaktiven Debugger.
/// </summary>
public static class DebugCommand
{
    public static int Run(CliArguments args)
    {
        string? path = args.Positional.Count > 0 ? args.Positional[0] : null;
        string? archivePath;

        if (path == null || Directory.Exists(path))
        {
            // Komfort: ohne Argument (oder mit Projektordner) erst bauen.
            if (path != null)
            {
                int buildResult = BuildCommand.Run(new CliArguments { Command = "build", Positional = { path } });
                if (buildResult != 0) return buildResult;
            }
            archivePath = FindNewestAppArchive(path ?? Directory.GetCurrentDirectory());
            if (archivePath == null)
            {
                Console.Error.WriteLine("Fehler: Kein .hxa-Archiv gefunden. Erst 'helix build' ausführen.");
                return 1;
            }
        }
        else if (File.Exists(path))
        {
            if (path.EndsWith(HelixFormat.LibExtension, StringComparison.Ordinal))
            {
                Console.Error.WriteLine($"Fehler: '{path}' ist eine Bibliothek und kann nicht debuggt werden.");
                return 1;
            }
            archivePath = path;
        }
        else
        {
            Console.Error.WriteLine($"Fehler: '{path}' wurde nicht gefunden.");
            return 2;
        }

        var errors = new List<string>();
        var opened = new List<IDisposable>();
        try
        {
            var app = new ArchiveReader(archivePath);
            string appDirectory = Path.GetDirectoryName(Path.GetFullPath(archivePath));
            string? bclPath = BclLocator.Find(args.Option("bcl"), appDirectory);

            var set = ArchiveSetBuilder.Build(app, bclPath, errors, opened);
            if (set == null)
            {
                foreach (string error in errors) Console.Error.WriteLine("Fehler: " + error);
                return 1;
            }

            var vm = new VirtualMachine(set);
            var controller = new DebugController();
            vm.Debug = controller;

            var repl = new DebuggerRepl(vm, controller, app, Console.In, Console.Out);
            return repl.Run(args.AfterDoubleDash.ToArray());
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

    private static string? FindNewestAppArchive(string projectDir)
    {
        string binDir = Path.Combine(projectDir, "bin");
        if (!Directory.Exists(binDir)) return null;
        return Directory.EnumerateFiles(binDir, "*" + HelixFormat.AppExtension)
            .Where(f => !f.EndsWith(HelixFormat.LibExtension, StringComparison.Ordinal))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }
}
