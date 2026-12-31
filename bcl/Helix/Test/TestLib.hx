// Die Helix-Testbibliothek: Assertions und Runner für Unit-Tests.
// Sie liegt als eigenes Package (test.lib.hxa) neben der BCL und wird nur
// von "helix test" eingebunden — normale Builds verweisen nie darauf.
//
// Tests werden mit dem [Test]-Attribut markiert und müssen statisch sein:
//
//   [Test]
//   public static void AddiertKorrekt()
//   {
//       Assert.Equal(4, Rechner.Add(2, 2));
//   }
//
// "helix test" erkennt alle [Test]-Methoden, erzeugt einen Einstiegspunkt,
// der jeden Test einzeln aufruft (Fehler in einem Test stoppen die anderen
// nicht), und liefert die Anzahl fehlgeschlagener Tests als Exit-Code.
using System;
using System.Collections;

namespace Helix.Test
{
    /// Wird von den Assert-Methoden geworfen, wenn eine Prüfung fehlschlägt.
    public class AssertionException : Exception
    {
        public AssertionException(string message) : base(message)
        {
        }
    }

    /// Prüfungen für Unit-Tests. Jede Methode wirft bei Fehlschlag eine
    /// AssertionException mit einer beschreibenden Meldung.
    public static class Assert
    {
        /// Prüft, dass die Bedingung wahr ist.
        public static void True(bool condition, string message)
        {
            if (!condition) { throw new AssertionException(message); }
        }

        public static void True(bool condition)
        {
            True(condition, "Erwartet: true");
        }

        /// Prüft, dass die Bedingung falsch ist.
        public static void False(bool condition, string message)
        {
            True(!condition, message);
        }

        public static void False(bool condition)
        {
            True(!condition, "Erwartet: false");
        }

        /// Prüft Wertgleichheit (int, long, string, bool — dynamischer Vergleich).
        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!(expected == actual))
            {
                throw new AssertionException(message + " Erwartet: " + expected + ", erhalten: " + actual);
            }
        }

        public static void Equal<T>(T expected, T actual)
        {
            Equal<T>(expected, actual, "Werte sind nicht gleich.");
        }

        /// Gleitkommavergleich mit Toleranz (genaue Bitgleichheit ist bei
        /// Berechnungen selten sinnvoll).
        public static void Equal(double expected, double actual, double tolerance)
        {
            double differenz = expected - actual;
            if (differenz < 0) { differenz = -differenz; }
            if (!(differenz <= tolerance))
            {
                throw new AssertionException("Gleitkommawerte weichen ab. Erwartet: " + expected + ", erhalten: " + actual);
            }
        }

        /// Prüft, dass der Code eine Ausnahme wirft (beliebiger Typ).
        public static void Throws(Action code)
        {
            try
            {
                code();
            }
            catch (Exception)
            {
                return; // erwartet: irgendeine Ausnahme
            }
            throw new AssertionException("Es wurde eine Ausnahme erwartet, aber keine geworfen.");
        }

        /// Prüft, dass der Code KEINE Ausnahme wirft.
        public static void DoesNotThrow(Action code)
        {
            code();
        }

        /// Markiert einen Test sofort als fehlgeschlagen.
        public static void Fail(string message)
        {
            throw new AssertionException(message);
        }
    }

    /// Führt die registrierten Tests nacheinander aus. Ein Fehler in einem
    /// Test stoppt die übrigen nicht. RunAll liefert die Anzahl der
    /// fehlgeschlagenen Tests (0 = alles bestanden) — sie wird zum
    /// Exit-Code des Testlaufs.
    public class TestRunner
    {
        private List<string> names;
        private List<Action> tests;

        public TestRunner()
        {
            this.names = new List<string>();
            this.tests = new List<Action>();
        }

        /// Registriert einen Test (Name nur für die Ausgabe).
        public void Add(string name, Action test)
        {
            this.names.Add(name);
            this.tests.Add(test);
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
                catch (AssertionException fehl)
                {
                    fehlgeschlagen = fehlgeschlagen + 1;
                    Console.WriteLine("  ✗ " + this.names[i] + " — " + fehl.Message);
                }
                catch (Exception anderer)
                {
                    fehlgeschlagen = fehlgeschlagen + 1;
                    Console.WriteLine("  ✗ " + this.names[i] + " — Ausnahme: " + anderer.Message);
                }
            }
            Console.WriteLine("");
            Console.WriteLine(bestanden + " bestanden, " + fehlgeschlagen + " fehlgeschlagen ("
                + this.tests.Count + " gesamt).");
            return fehlgeschlagen;
        }
    }
}
