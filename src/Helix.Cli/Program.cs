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
        // umgeleiteten Strömen kann das fehlschlagen – dann bleibt alles beim Alten.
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
              helix build [pfad]               Projekt kompilieren -> bin/<name>.hxa
              helix run <app.hxa> [-- args]    Archiv ausführen
              helix debug <app.hxa>            Im Debugger ausführen
              helix dump <archiv> [--code]     Archivinhalt/Bytecode anzeigen
              helix doc <archiv> [--out <md>]  Markdown-Doku aus ///-Kommentaren
              helix version                    Version anzeigen

            Optionen für build:
              --lib                Als Bibliothek bauen (.lib.hxa, kein Entry-Point)
              --embed              Referenzierte Bibliotheken ins Archiv einbetten
              --ref <datei>        Bibliothek referenzieren (mehrfach möglich)
              --bcl <datei>        Pfad zur Basisklassenbibliothek überschreiben
              --name <name>        Archivname überschreiben (Standard: Ordnername)
              --out <datei>        Ausgabepfad überschreiben
              --no-src             Quelltexte nicht ins Archiv packen

            Konventionen (statt einer Projektdatei):
              src/                 Quellcode (oder *.hx direkt im Projektordner)
              libs/                Referenzierte Bibliotheken (*.lib.hxa)
              bin/                 Ausgabe; referenzierte Libs landen in bin/libs/
            """);
    }
}
