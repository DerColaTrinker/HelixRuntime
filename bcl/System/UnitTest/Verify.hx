// Verifikation von Mock-Aufrufen: arbeitet auf dem Protokoll, das jede
// Mock-Instanz führt (Einträge im Format "Methode(arg1, arg2)").
using System;
using System.Collections;

namespace System.UnitTest
{
    /// Prüfungen für Mock-Protokolle.
    public static class Verify
    {
        /// Prüft, dass die Methode mindestens einmal gerufen wurde.
        public static void Gerufen(List<string> protokoll, string methode)
        {
            if (AnzahlAufrufe(protokoll, methode) == 0)
            {
                throw new AssertionException("Die Methode '" + methode + "' wurde nie gerufen.");
            }
        }

        /// Prüft, dass die Methode genau "erwartet"-mal gerufen wurde.
        public static void Anzahl(List<string> protokoll, string methode, int erwartet)
        {
            int tatsächlich = AnzahlAufrufe(protokoll, methode);
            if (tatsächlich != erwartet)
            {
                throw new AssertionException("Die Methode '" + methode + "' wurde " + tatsächlich
                    + "-mal gerufen, erwartet: " + erwartet + ".");
            }
        }

        /// Prüft, dass die Methode NIEMALS gerufen wurde.
        public static void Niemals(List<string> protokoll, string methode)
        {
            if (AnzahlAufrufe(protokoll, methode) > 0)
            {
                throw new AssertionException("Die Methode '" + methode + "' sollte nie gerufen werden.");
            }
        }

        /// Zählt die Protokoll-Einträge einer Methode ("Methode(" beginnt).
        private static int AnzahlAufrufe(List<string> protokoll, string methode)
        {
            int anzahl = 0;
            for (int i = 0; i < protokoll.Count; i++)
            {
                if (protokoll[i].StartsWith(methode + "(")) { anzahl = anzahl + 1; }
            }
            return anzahl;
        }
    }
}
