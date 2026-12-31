// Standardausnahmen der Runtime – die VM erzeugt sie bei Laufzeitfehlern
// (Null-Zugriff, Division durch 0, Index außerhalb, ungültiger Cast, ...).
namespace System
{
    public class NullReferenceException : Exception
    {
        public NullReferenceException(string message) : base(message)
        {
        }
    }
}
