// Die Basisklasse aller Ausnahmen. Der Compiler prüft bei throw und catch,
// dass die beteiligten Typen von Exception erben.
namespace System
{
    public class Exception
    {
        private string message;

        public Exception()
        {
            this.message = "";
        }

        public Exception(string message)
        {
            this.message = message;
        }

        public string Message
        {
            get { return this.message; }
        }

        public override string ToString()
        {
            return this.GetType().Name + ": " + this.message;
        }
    }
}
