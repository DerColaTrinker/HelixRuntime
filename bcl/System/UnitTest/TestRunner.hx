// Führt die registrierten Tests nacheinander aus. Der vom Compiler
// erzeugte Testlauf ("helix test") meldet jeden [Test] per Add an und
// ruft RunAll auf: Ein Fehler in einem Test stoppt die übrigen nicht,
// und der Rückgabewert (Anzahl der Fehlschläge) wird zum Exit-Code.
using System;
using System.Collections;

namespace System.UnitTest
{
    /// Führt die registrierten Tests nacheinander aus.
    public class TestRunner
    {
        private List<string> names;
        private List<Action> tests;
        private int skipped;

        public TestRunner()
        {
            this.names = new List<string>();
            this.tests = new List<Action>();
            this.skipped = 0;
        }

        /// Registriert einen Test (Name nur für die Ausgabe).
        public void Add(string name, Action action)
        {
            this.names.Add(name);
            this.tests.Add(action);
        }

        /// Überspringt einen Test (z. B. per [Ignore("Grund")]) — zählt
        /// weder als bestanden noch als fehlgeschlagen.
        public void Skip(string name, string reason)
        {
            this.skipped = this.skipped + 1;
            Console.WriteLine("  ⊘ " + name + " — übersprungen: " + reason);
        }

        /// Führt alle Tests aus und liefert die Anzahl der Fehlschläge.
        public int RunAll()
        {
            int bestanden = 0;
            int fehlgeschlagen = 0;
            for (int i = 0; i < this.tests.Count; i++)
            {
                try
                {
                    this.tests[i]();
                    bestanden = bestanden + 1;
                    Console.WriteLine("  ✓ " + this.names[i]);
                }
                catch (AssertionException failure)
                {
                    fehlgeschlagen = fehlgeschlagen + 1;
                    Console.WriteLine("  ✗ " + this.names[i] + " — " + failure.Message);
                }
                catch (Exception other)
                {
                    fehlgeschlagen = fehlgeschlagen + 1;
                    Console.WriteLine("  ✗ " + this.names[i] + " — Ausnahme: " + other.Message);
                }
            }
            Console.WriteLine("");
            if (this.skipped > 0)
            {
                Console.WriteLine(bestanden + " bestanden, " + fehlgeschlagen + " fehlgeschlagen, "
                    + this.skipped + " übersprungen (" + this.tests.Count + " gesamt).");
            }
            else
            {
                Console.WriteLine(bestanden + " bestanden, " + fehlgeschlagen + " fehlgeschlagen ("
                    + this.tests.Count + " gesamt).");
            }
            return fehlgeschlagen;
        }
    }
}
