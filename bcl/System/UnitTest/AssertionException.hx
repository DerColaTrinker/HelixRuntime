// Die Ausnahme, die alle Assert-Prüfungen werfen, wenn sie fehlschlagen.
// Der TestRunner fängt sie und meldet den Test als fehlgeschlagen — andere
// Ausnahmen (Fehler im Testcode selbst) werden separat gemeldet.
using System;

namespace System.UnitTest
{
    /// Wird von den Assert-Methoden geworfen, wenn eine Prüfung fehlschlägt.
    public class AssertionException : Exception
    {
        public AssertionException(string message) : base(message)
        {
        }
    }
}
