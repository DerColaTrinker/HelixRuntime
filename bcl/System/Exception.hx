// Die Basisklasse aller Ausnahmen. Der Compiler prüft bei throw und catch,
// dass die beteiligten Typen von Exception erben.
//
// Der Stack Trace wird von der VM beim ERSTEN Werfen in das Feld
// "stackTrace" geschrieben (wie in .NET: erneutes Werfen bewahrt die
// ursprüngliche Stelle). Zeilenformat wie im Fehlerausdruck der VM:
// "   bei Typ::Methode in datei:zeile".
namespace System
{
    public class Exception
    {
        private string message;
        private string stackTrace;

        public Exception()
        {
            this.message = "";
            this.stackTrace = "";
        }

        public Exception(string message)
        {
            this.message = message;
            this.stackTrace = "";
        }

        public string Message
        {
            get { return this.message; }
        }

        // Aufrufkette zum Zeitpunkt des Werfens ("" wenn nie geworfen).
        public string StackTrace
        {
            get { return this.stackTrace; }
        }

        public override string ToString()
        {
            return this.GetType().Name + ": " + this.message;
        }
    }
}
