// Die Konsole: Schreiben und Lesen über Intrinsics der Runtime.
// Es gibt Überladungen für string und object – der Compiler wählt die
// passende aus (bei object wird ToString() virtuell aufgerufen).
namespace System
{
    public static class Console
    {
        public static extern void WriteLine(string text);

        public static extern void WriteLine(object value);

        public static extern void Write(string text);

        public static extern void Write(object value);

        public static extern string ReadLine();

        /// <summary>Wartet auf eine Taste und liefert das Zeichen (ohne Echo;
        /// '\0' am Stream-Ende bei umgeleiteter Eingabe).</summary>
        public static extern char ReadKey();

        // Fehlerausgabe (stderr).
        public static extern void WriteError(string text);

        public static extern void WriteErrorLine(string text);
    }
}
