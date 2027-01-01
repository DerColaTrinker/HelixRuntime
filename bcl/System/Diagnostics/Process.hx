// Ein externer Prozess: Start(blockierend erwartet), auf das Ende warten
// (liefert den Exit-Code) und die gesammelte Standard-Ausgabe lesen.
// Die VM startet den Prozess mit umgeleiteter Ausgabe und sammelt sie
// parallel zum Warten (kein Pipe-Puffer-Deadlock bei viel Ausgabe).
namespace System.Diagnostics
{
    public class Process
    {
        private int handle;

        private Process(int handle)
        {
            this.handle = handle;
        }

        /// <summary>Startet ein Programm mit Argumenten (z. B. "/bin/sh", "-c \"echo hallo\"").</summary>
        public static extern Process Start(string fileName, string arguments);

        /// <summary>Blockiert bis zum Ende und liefert den Exit-Code.</summary>
        public extern int WaitForExit();

        /// <summary>Die gesammelte Standard-Ausgabe (nach WaitForExit vollständig).</summary>
        public extern string ReadOutput();
    }
}
