// Die Ausnahme dafür, dass ein gesuchter Member (typischerweise ein
// Konstruktor für Activator.CreateInstance) nicht existiert.
namespace System
{
    public class MissingMethodException : Exception
    {
        public MissingMethodException(string message) : base(message)
        {
        }
    }
}
