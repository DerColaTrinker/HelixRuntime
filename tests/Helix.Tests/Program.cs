namespace Helix.Tests;

/// <summary>
/// Minimaler Test-Runner (bewusst ohne NuGet-Abhängigkeiten wie xunit,
/// damit das Projekt auch offline baut). Führt alle Testgruppen aus und
/// liefert Exit-Code 1, wenn ein Test fehlschlägt.
/// </summary>
public static class Program
{
    public static int Main()
    {
        var tests = new List<(string Name, Func<bool> Test)>();

        // Die BCL zuerst bauen – danach meldet sich der Runner.
        try
        {
            TestHost.BuildBcl();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        Console.WriteLine("BCL erfolgreich kompiliert.");
        Console.WriteLine();

        CompilerUnitTests.Register(tests);
        EndToEndTests.Register(tests);
        DebuggerTests.Register(tests);

        int passed = 0;
        int failed = 0;
        foreach (var (name, test) in tests)
        {
            bool ok;
            try
            {
                ok = test();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"    ✗ {name} — Ausnahme: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
                ok = false;
            }
            if (ok)
            {
                passed++;
                Console.WriteLine($"  ✓ {name}");
            }
            else
            {
                failed++;
                Console.WriteLine($"  ✗ {name}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"{passed} bestanden, {failed} fehlgeschlagen ({tests.Count} gesamt).");
        return failed == 0 ? 0 : 1;
    }
}
