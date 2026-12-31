using Helix.Common;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// Der REPL-Debugger: interaktive Konsole mit Breakpoints, Schrittmodus,
/// Aufrufkette, lokalen Variablen und Ausdrucksauswertung.
///
/// Ablauf: Erst wird das Programm geladen, aber noch nicht gestartet. Die
/// REPL nimmt Befehle entgegen (z. B. Breakpoints setzen). Mit "run" startet
/// das Programm; hält die VM an (Breakpoint/Schritt), übernimmt die REPL
/// wieder – sie läuft dann im StoppedCallback der VM.
/// </summary>
public sealed class DebuggerRepl
{
    private readonly VirtualMachine _vm;
    private readonly DebugController _controller;
    private readonly ArchiveReader _app;
    private readonly TextReader _in;
    private readonly TextWriter _out;
    private bool _programStarted;
    private bool _quit;

    /// <summary>
    /// Eingabe/Ausgabe sind injizierbar: Die CLI übergibt Console.In/Out,
    /// die Tests StringReader/StringWriter – so lässt sich der Debugger
    /// skriptgesteuert automatisiert testen.
    /// </summary>
    public DebuggerRepl(VirtualMachine vm, DebugController controller, ArchiveReader app,
        TextReader input, TextWriter output)
    {
        _vm = vm;
        _controller = controller;
        _app = app;
        _in = input;
        _out = output;
        _controller.StoppedCallback = OnStopped;
    }

    /// <summary>Startet die REPL-Sitzung; Rückgabe = Exit-Code des Programms.</summary>
    public int Run(string[] programArgs)
    {
        _out.WriteLine("Helix-Debugger. 'help' zeigt alle Befehle.");
        _out.WriteLine();

        // Solange das Programm nicht läuft: Kommandos entgegennehmen.
        while (!_programStarted && !_quit)
        {
            _out.Write("helix(db)> ");
            string? line = _in.ReadLine();
            if (line == null) break;
            HandlePreRunCommand(line.Trim());
        }

        if (_quit) return 0;

        var result = _vm.RunProgram(_app, programArgs);
        if (result.UncaughtException)
        {
            _out.WriteLine($"Das Programm wurde durch eine unbehandelte Ausnahme beendet (Code {result.ExitCode}).");
        }
        else
        {
            _out.WriteLine($"Das Programm wurde beendet (Code {result.ExitCode}).");
        }
        return result.ExitCode;
    }

    // ==================================================================
    // Befehle vor dem Start
    // ==================================================================

    private void HandlePreRunCommand(string line)
    {
        var parts = SplitCommand(line);
        switch (parts.Command)
        {
            case "b":
            case "break":
                AddBreakpoint(parts.Argument);
                break;
            case "bl":
            case "breakpoints":
                ListBreakpoints();
                break;
            case "d":
            case "delete":
                DeleteBreakpoint(parts.Argument);
                break;
            case "r":
            case "run":
                StartProgram();
                break;
            case "help":
            case "h":
            case "?":
                PrintHelp();
                break;
            case "q":
            case "quit":
            case "exit":
                _quit = true;
                break;
            case "":
                break;
            default:
                _out.WriteLine($"Unbekannter Befehl '{parts.Command}' – 'help' zeigt alle Befehle.");
                break;
        }
    }

    private void StartProgram()
    {
        // Temporären Breakpoint auf den Einstiegspunkt setzen, damit das
        // Programm an der ersten Zeile anhält.
        var entry = VirtualMachine.FindEntryPoint(_vm.Archives, _app);
        if (entry != null)
        {
            string methodRef = entry.DeclaringType.FullName + "::" + entry.Name;
            _controller.AddBreakpoint(new Breakpoint(null, 0, methodRef));
        }
        _controller.SetMode(DebugController.StopMode.Continue, _vm, null!);
        // SetMode braucht einen Frame – vor dem Start gibt es noch keinen;
        // der Modus "Continue" ignoriert den Referenzpunkt ohnehin.
        _programStarted = true;
        _out.WriteLine("Programm gestartet...");
    }

    // ==================================================================
    // Befehle bei angehaltener Ausführung (StoppedCallback)
    // ==================================================================

    private void OnStopped(VirtualMachine vm, Frame frame)
    {
        var (file, line) = vm.GetSourceLocation(frame.Method, frame.LastInstrStart);
        _out.WriteLine();
        _out.WriteLine($"Unterbrochen in {frame.Method.DeclaringType.FullName}::{frame.Method.Name}"
                          + (file != null ? $" ({file}:{Math.Max(line, 1)})" : ""));

        while (true)
        {
            _out.Write("helix(db)> ");
            string? raw = _in.ReadLine();
            if (raw == null) { _quit = true; throw new ProcessExitSignal(0); }
            string line2 = raw.Trim();
            if (line2.Length == 0) continue;

            var parts = SplitCommand(line2);
            switch (parts.Command)
            {
                case "c":
                case "continue":
                    _controller.SetMode(DebugController.StopMode.Continue, vm, frame);
                    return;
                case "s":
                case "step":
                    _controller.SetMode(DebugController.StopMode.StepInto, vm, frame);
                    return;
                case "n":
                case "next":
                    _controller.SetMode(DebugController.StopMode.StepOver, vm, frame);
                    return;
                case "f":
                case "finish":
                    _controller.SetMode(DebugController.StopMode.StepOut, vm, frame);
                    return;
                case "bt":
                case "backtrace":
                    PrintBacktrace(vm);
                    break;
                case "locals":
                    PrintLocals(vm, frame);
                    break;
                case "p":
                case "print":
                    if (parts.Argument.Length == 0) { _out.WriteLine("Verwendung: p <ausdruck>"); break; }
                    _out.WriteLine(DebugExpressionEvaluator.Evaluate(vm, frame, parts.Argument));
                    break;
                case "l":
                case "list":
                    PrintSource(vm, file, line);
                    break;
                case "b":
                case "break":
                    AddBreakpoint(parts.Argument);
                    break;
                case "bl":
                case "breakpoints":
                    ListBreakpoints();
                    break;
                case "d":
                case "delete":
                    DeleteBreakpoint(parts.Argument);
                    break;
                case "help":
                case "h":
                case "?":
                    PrintHelp();
                    break;
                case "q":
                case "quit":
                case "exit":
                    _quit = true;
                    throw new ProcessExitSignal(0);
                default:
                    _out.WriteLine($"Unbekannter Befehl '{parts.Command}' – 'help' zeigt alle Befehle.");
                    break;
            }
        }
    }

    // ==================================================================
    // Einzelne Befehle
    // ==================================================================

    private void AddBreakpoint(string argument)
    {
        // Form 1: datei.hx:zeile   Form 2: Typ::Methode
        int colon = argument.LastIndexOf(':');
        if (colon > 0 && int.TryParse(argument[(colon + 1)..], out int lineNumber))
        {
            string file = argument[..colon];
            int id = _controller.AddBreakpoint(new Breakpoint(file, lineNumber, null));
            _out.WriteLine($"Breakpoint #{id} gesetzt: {file}:{lineNumber}");
            return;
        }
        if (argument.Contains("::", StringComparison.Ordinal))
        {
            int id = _controller.AddBreakpoint(new Breakpoint(null, 0, argument));
            _out.WriteLine($"Breakpoint #{id} gesetzt: Methode {argument}");
            return;
        }
        _out.WriteLine("Verwendung: b <datei.hx>:<zeile>  oder  b <Typ::Methode>");
    }

    private void ListBreakpoints()
    {
        if (_controller.Breakpoints.Count == 0)
        {
            _out.WriteLine("Keine Breakpoints gesetzt.");
            return;
        }
        foreach (var breakpoint in _controller.Breakpoints)
        {
            _out.WriteLine(breakpoint.Format());
        }
    }

    private void DeleteBreakpoint(string argument)
    {
        if (!int.TryParse(argument, out int id))
        {
            _out.WriteLine("Verwendung: d <nummer>");
            return;
        }
        var breakpoint = _controller.Breakpoints.FirstOrDefault(b => b.Id == id);
        if (breakpoint == null)
        {
            _out.WriteLine($"Kein Breakpoint mit Nummer {id}.");
            return;
        }
        _controller.Breakpoints.Remove(breakpoint);
        _out.WriteLine($"Breakpoint #{id} entfernt.");
    }

    private void PrintBacktrace(VirtualMachine vm)
    {
        int index = 0;
        for (int i = vm.Frames.Count - 1; i >= 0; i--)
        {
            var frame = vm.Frames[i];
            var (file, line) = vm.GetSourceLocation(frame.Method, frame.LastInstrStart);
            _out.WriteLine($"  #{index++} {frame.Method.DeclaringType.FullName}::{frame.Method.Name}"
                              + (file != null ? $" in {file}:{Math.Max(line, 1)}" : ""));
        }
    }

    private void PrintLocals(VirtualMachine vm, Frame frame)
    {
        bool any = false;
        foreach (var (name, value) in vm.GetFrameLocals(frame))
        {
            if (name == "this")
            {
                _out.WriteLine($"  this = {DebugExpressionEvaluator.FormatValue(vm, value)}");
                continue;
            }
            _out.WriteLine($"  {name} = {DebugExpressionEvaluator.FormatValue(vm, value)}");
            any = true;
        }
        if (!any) _out.WriteLine("  (keine lokalen Variablen)");
    }

    private void PrintSource(VirtualMachine vm, string? file, int line)
    {
        string? source = ReadSource(file);
        if (source == null)
        {
            _out.WriteLine("Quelltext nicht verfügbar (mit --no-src gebaut?).");
            return;
        }
        string[] lines = source.Replace("\r\n", "\n").Split('\n');
        int current = Math.Max(line, 1);
        int start = Math.Max(1, current - 5);
        int end = Math.Min(lines.Length, current + 10);
        for (int i = start; i <= end; i++)
        {
            string marker = i == current ? "=>" : "  ";
            _out.WriteLine($"{marker} {i,4} {lines[i - 1]}");
        }
    }

    /// <summary>Liest eine Quelldatei: erst aus dem Archiv, dann von der Festplatte.</summary>
    private string? ReadSource(string? file)
    {
        if (file == null) return null;

        // Im Archiv liegen die Quellen unter "src/<ursprünglicher Pfad>".
        string? fromArchive = _app.TryReadSource(HelixFormat.SourceFolder + file);
        if (fromArchive != null) return fromArchive;

        string onDisk = Path.Combine(Directory.GetCurrentDirectory(), file);
        if (File.Exists(onDisk)) return File.ReadAllText(onDisk);
        return null;
    }

    private void PrintHelp()
    {
        _out.WriteLine("""
            Befehle:
              b <datei.hx>:<zeile> | b <Typ::Methode>   Breakpoint setzen
              bl                    Breakpoints auflisten
              d <nummer>            Breakpoint löschen
              r                     Programm starten
              c                     Fortsetzen
              s / n / f             Schritt hinein / über / bis Rückkehr
              bt                    Aufrufkette anzeigen
              locals                Lokale Variablen anzeigen
              p <ausdruck>          Ausdruck auswerten
              l                     Quelltext um die aktuelle Stelle anzeigen
              help                  Diese Hilfe
              q                     Debugger beenden
            """);
    }

    private static (string Command, string Argument) SplitCommand(string line)
    {
        int space = line.IndexOf(' ');
        if (space < 0) return (line, "");
        return (line[..space], line[(space + 1)..].Trim());
    }
}
