// Verifikation von Mock-Aufrufen: arbeitet auf dem Log, das jede
// Mock-Instanz führt (Einträge im Format "Methode(arg1, arg2)").
using System;
using System.Collections;

namespace System.UnitTest
{
    /// Prüfungen für Mock-Logs.
    public static class Verify
    {
        /// Prüft, dass die Methode mindestens einmal gerufen wurde.
        public static void Called(List<string> log, string method)
        {
            if (callCount(log, method) == 0)
            {
                throw new AssertionException("Die Methode '" + method + "' wurde nie gerufen.");
            }
        }

        /// Prüft, dass die Methode genau "expected"-mal gerufen wurde.
        public static void CallCount(List<string> log, string method, int expected)
        {
            int actual = callCount(log, method);
            if (actual != expected)
            {
                throw new AssertionException("Die Methode '" + method + "' wurde " + actual
                    + "-mal gerufen, expected: " + expected + ".");
            }
        }

        /// Prüft, dass die Methode NIEMALS gerufen wurde.
        public static void Never(List<string> log, string method)
        {
            if (callCount(log, method) > 0)
            {
                throw new AssertionException("Die Methode '" + method + "' sollte nie gerufen werden.");
            }
        }

        /// Zählt die Log-Einträge einer Methode ("Methode(" beginnt).
        private static int callCount(List<string> log, string method)
        {
            int count = 0;
            for (int i = 0; i < log.Count; i++)
            {
                if (log[i].StartsWith(method + "(")) { count = count + 1; }
            }
            return count;
        }
    }
}
