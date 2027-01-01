// Sammlungs-Assertions für Unit-Tests: elementweiser Vergleich und
// Inhaltsprüfungen für Arrays und Listen. Fehlschläge werfen eine
// AssertionException mit dem Index bzw. der Abweichung in der Meldung.
using System;
using System.Collections;

namespace System.UnitTest
{
    /// Prüfungen für Arrays und Listen.
    public static class AssertCollection
    {
        /// Prüft zwei int-Arrays elementweise.
        public static void Equal(int[] expected, int[] actual)
        {
            if (expected.Length != actual.Length)
            {
                throw new AssertionException("Array-Längen weichen ab. Erwartet: " + expected.Length
                    + ", erhalten: " + actual.Length);
            }
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                {
                    throw new AssertionException("Arrays weichen bei Index " + i + " ab. Erwartet: "
                        + expected[i] + ", erhalten: " + actual[i]);
                }
            }
        }

        /// Prüft zwei string-Arrays elementweise.
        public static void Equal(string[] expected, string[] actual)
        {
            if (expected.Length != actual.Length)
            {
                throw new AssertionException("Array-Längen weichen ab. Erwartet: " + expected.Length
                    + ", erhalten: " + actual.Length);
            }
            for (int i = 0; i < expected.Length; i++)
            {
                if (expected[i] != actual[i])
                {
                    throw new AssertionException("Arrays weichen bei Index " + i + " ab. Erwartet: '"
                        + expected[i] + "', erhalten: '" + actual[i] + "'");
                }
            }
        }

        /// Prüft zwei double-Arrays elementweise (mit Toleranz).
        public static void Equal(double[] expected, double[] actual, double tolerance)
        {
            if (expected.Length != actual.Length)
            {
                throw new AssertionException("Array-Längen weichen ab. Erwartet: " + expected.Length
                    + ", erhalten: " + actual.Length);
            }
            for (int i = 0; i < expected.Length; i++)
            {
                double differenz = expected[i] - actual[i];
                if (differenz < 0) { differenz = -differenz; }
                if (!(differenz <= tolerance))
                {
                    throw new AssertionException("Arrays weichen bei Index " + i + " ab. Erwartet: "
                        + expected[i] + ", erhalten: " + actual[i]);
                }
            }
        }

        /// Prüft, dass die Liste den Wert enthält.
        public static void Contains<T>(List<T> list, T value)
        {
            if (!list.Contains(value))
            {
                throw new AssertionException("Die Liste enthält den Wert " + value + " nicht.");
            }
        }

        /// Prüft, dass die Liste leer ist.
        public static void IsEmpty<T>(List<T> list)
        {
            if (list.Count != 0)
            {
                throw new AssertionException("Die Liste sollte leer sein, hat aber " + list.Count + " Elemente.");
            }
        }

        /// Prüft die Anzahl der Elemente in der Liste.
        public static void Count<T>(List<T> list, int expected)
        {
            if (list.Count != expected)
            {
                throw new AssertionException("Erwartete Anzahl: " + expected + ", erhalten: " + list.Count);
            }
        }
    }
}
