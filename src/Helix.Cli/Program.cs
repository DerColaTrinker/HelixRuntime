using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// Einstiegspunkt der helix-CLI. Verteilt die Befehle:
///   new, build, run, debug, help, version
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        // Deutsche Ausgaben in der Windows-Konsole: UTF-8 aktivieren. Bei
        // umgeleiteten Strömen kann das fehlschlagen – dann bleibt all beim Alten.
        try
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Console.InputEncoding = System.Text.Encoding.UTF8;
        }
        catch
        {
            // ignoriert: Umleitung (Datei/Pipe) funktioniert trotzdem.
        }

        var parsed = CliArguments.Parse(args);

        switch (parsed.Command)
        {
            case null:
                PrintHelp();
                return 0;
            case "help":
            case "--help":
            case "-h":
                PrintHelp();
                return 0;
            case "version":
            case "--version":
                Console.WriteLine("helix " + HelixFormat.ToolVersion + " (HCS-Compiler & Runtime)");
                return 0;
            case "new":
                return NewCommand.Run(parsed);
            case "build":
                return BuildCommand.Run(parsed);
            case "run":
                return RunCommand.Run(parsed);
            case "debug":
                return DebugCommand.Run(parsed);
            case "dump":
                return DumpCommand.Run(parsed);
            case "doc":
                return DocCommand.Run(parsed);
            case "test":
                return TestCommand.Run(parsed);
            case "add":
                return AddCommand.Run(parsed);
            default:
                Console.Error.WriteLine($"Unbekannter Befehl '{parsed.Command}'.");
                Console.Error.WriteLine();
                PrintHelp();
                return 2;
        }
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            helix – Compiler und Runtime für HCS (Helix-C#)

            Verwendung:
              helix new <name> [--lib]         Neues Projekt anlegen (src/Main.hx)
              helix build [path]               Projekt kompilieren -> bin/<name>.hxa
              helix run <app.hxa> [-- args]    Archiv ausführen
              helix add <lib.hxa>              Bibliothek ins Projekt installieren
              helix debug <app.hxa>            Im Debugger ausführen
              helix dump <archiv> [--code]     archiveContent/Bytecode anzeigen
              helix doc <archiv> [--out <ordner>]  Markdown-Doku (index.md + Typ-Dateien)
              helix version                    Version anzeigen

            Optionen für build:
              --lib                Als Bibliothek bauen (.lib.hxa, kein Entry-Point)
              --embed              Referenzierte Bibliotheken ins Archiv einbetten
              --ref <file>        Bibliothek referenzieren (mehrfach möglich)
              --bcl <file>        Pfad zur BaseClassLibrary überschreiben
              --name <name>        Archivname überschreiben (Standard: Ordnername)
              --out <file>        outputPath überschreiben
              --no-src             sourceTexts nicht ins Archiv packen

            Konventionen (statt einer projectFile):
              src/                 sourceCode (oder *.hx direkt im Projektordner)
              libs/                Referenzierte Bibliotheken (*.lib.hxa)
              bin/                 output; referenzierte Libs landen in bin/libs/
            """);
    }
}
