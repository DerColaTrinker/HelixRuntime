using Helix.Cli;
using Helix.Common;
using Helix.Runtime;

namespace Helix.Tests;

/// <summary>
/// Automatisierte Debugger-Tests: Der REPL-Debugger bekommt seine Befehle
/// skriptgesteuert über einen StringReader und seine Ausgabe läuft in einen
/// StringWriter – genau wie ein Nutzer an der Konsole, nur prüfbar.
/// </summary>
public static class DebuggerTests
{
    public static void Register(List<(string Name, Func<bool> Test)> tests)
    {
        tests.Add(("Debugger: Methoden-Breakpoint + locals + print", TestMethodBreakpoint));
        tests.Add(("Debugger: Zeilen-Breakpoint + Schrittmodus", TestLineBreakpointAndStep));
        tests.Add(("Debugger: unbehandelte Ausnahme", TestUncaughtException));
    }

    private static (string ReplOutput, string ProgramOutput, int ExitCode) RunSession(string source, string commands)
    {
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success)
        {
            throw new InvalidOperationException("Kompilierung fehlgeschlagen: " + string.Join("\n", diag.FormatAll()));
        }

        var app = new ArchiveReader(archive!, "app");
        var bcl = new ArchiveReader(TestHost.BuildBcl(), "bcl");
        try
        {
            var set = ArchiveSet.Create(new[] { app, bcl });
            if (set.Errors.Count > 0)
            {
                throw new InvalidOperationException("Archiv-Set-Fehler: " + string.Join("; ", set.Errors));
            }

            var programOutput = new StringWriter();
            var vm = new VirtualMachine(set)
            {
                Out = programOutput,
                Error = new StringWriter(),
            };
            var controller = new DebugController();
            vm.Debug = controller;

            var replOutput = new StringWriter();
            var repl = new DebuggerRepl(vm, controller, app, new StringReader(commands), replOutput);
            int exitCode = repl.Run(Array.Empty<string>());
            return (replOutput.ToString(), programOutput.ToString(), exitCode);
        }
        finally
        {
            app.Dispose();
            bcl.Dispose();
        }
    }

    private static bool TestMethodBreakpoint()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Animal
                {
                    private string name;

                    public Animal(string name)
                    {
                        this.name = name;
                    }

                    public string Name
                    {
                        get { return this.name; }
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Animal t = new Animal("Katze");
                        Console.WriteLine(t.Name);
                    }
                }
            }
            """;

        // Nach dem Einstiegs-Stop weiterlaufen -> Breakpoint im Konstruktor ->
        // dort Variablen ansehen und Ausdrücke auswerten -> fertiglaufen lassen.
        string commands = "b Demo.Animal::.ctor\nr\nc\nlocals\np name\np name.Length\nc\nq\n";
        var (replOutput, programOutput, exitCode) = RunSession(source, commands);

        return Check("Stop im Konstruktor", replOutput.Contains("Unterbrochen in Demo.Animal::.ctor"), replOutput)
            && Check("locals zeigt name", replOutput.Contains("name = \"Katze\""), replOutput)
            && Check("p name liefert String", replOutput.Contains("\"Katze\""), replOutput)
            && Check("p name.Length liefert 5",
                replOutput.Contains("> 5\n"), replOutput)
            && Check("Programm läuft fertig", exitCode == 0 && programOutput.Contains("Katze"), programOutput);
    }

    private static bool TestLineBreakpointAndStep()
    {
        // Zeilennummern bewusst stabil halten: Zeile 9, 10 und 11 sind die
        // drei WriteLine-Anweisungen.
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("eins");
                        Console.WriteLine("zwei");
                        Console.WriteLine("drei");
                    }
                }
            }
            """;

        // Einstiegs-Stop (Zeile 9) -> weiter -> Breakpoint Zeile 10 -> Schritt
        // zur Zeile 11 -> fertig.
        string commands = "b src/Main.hx:10\nr\nc\nn\nc\nq\n";
        var (replOutput, programOutput, exitCode) = RunSession(source, commands);

        return Check("Einstiegs-Stop in Zeile 9", replOutput.Contains("(src/Main.hx:9)"), replOutput)
            && Check("Zeilen-Breakpoint in Zeile 10", replOutput.Contains("(src/Main.hx:10)"), replOutput)
            && Check("Schritt zur Zeile 11", replOutput.Contains("(src/Main.hx:11)"), replOutput)
            && Check("Programmausgabe vollständig", programOutput == "eins\nzwei\ndrei\n", programOutput)
            && Check("Exit-Code 0", exitCode == 0, exitCode.ToString());
    }

    private static bool TestUncaughtException()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("vorher");
                        throw new Exception("boom");
                    }
                }
            }
            """;

        string commands = "r\nc\nq\n";
        var (replOutput, programOutput, exitCode) = RunSession(source, commands);

        return Check("Ausgabe vor dem Fehler", programOutput == "vorher\n", programOutput)
            && Check("Meldung über unbehandelte Ausnahme",
                replOutput.Contains("durch eine unbehandelte Ausnahme beendet (Code 1)"), replOutput)
            && Check("Exit-Code 1", exitCode == 1, exitCode.ToString());
    }

    private static bool Check(string name, bool condition, object detail)
    {
        if (!condition) Console.WriteLine($"    ✗ {name} — {detail}");
        return condition;
    }
}
