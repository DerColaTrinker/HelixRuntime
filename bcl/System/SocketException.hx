// Wird geworfen, wenn eine Socket-Operation fehlschlägt (Verbindung
// abgelehnt, Host nicht gefunden, Timeout, ...).
namespace System
{
    public class SocketException : Exception
    {
        public SocketException(string message) : base(message)
        {
        }
    }
}
