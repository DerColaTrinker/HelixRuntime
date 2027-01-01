// Prüfungen für Unit-Tests. Jede Methode wirft bei Fehlschlag eine
// AssertionException mit einer beschreibenden Meldung — der TestRunner
// fängt sie und zählt den Test als fehlgeschlagen.
using System;

namespace System.UnitTest
{
    /// Prüfungen für Unit-Tests.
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
}
