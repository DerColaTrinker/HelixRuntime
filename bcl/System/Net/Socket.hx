// Roher TCP-Socket: die VM stellt die irreduziblen Fähigkeiten bereit
// (Verbinden, Lauschen, Accept, Senden, Empfangen über Handles) — alles
// darüber (NetworkStream, TcpClient/TcpListener, HTTP) liegt in der BCL.
// Instanzen entstehen nur über Connect/Listen/Accept: Der Intrinsic setzt
// das Handle in Feld 0 (Muster wie bei FileStream).
namespace System.Net
{
    public class Socket
    {
        private int handle;

        private Socket(int handle)
        {
            this.handle = handle;
        }

        /// Baut eine TCP-Verbindung auf (Host-Name oder IP, z. B.
        /// "localhost" oder "127.0.0.1"). Wirft SocketException bei Fehlern.
        public static extern Socket Connect(string host, int port);

        /// Bindet einen Listen-Socket an den Port (0 = automatisch vergeben;
        /// der tatsächliche Port steht in LocalPort).
        public static extern Socket Listen(int port);

        /// Der tatsächlich gebundene Port (für Listen(0)).
        public extern int LocalPort();

        /// Blockiert, bis eine Verbindung eingeht, und liefert den
        /// verbundenen Socket.
        public extern Socket Accept();

        /// Sendet "count" Bytes ab "offset"; liefert die gesendete Anzahl.
        public extern int Send(byte[] data, int offset, int count);

        /// Empfängt bis zu "count" Bytes ab "offset"; liefert die Anzahl
        /// (0 = die Gegenseite hat die Verbindung geschlossen).
        public extern int Receive(byte[] buffer, int offset, int count);

        /// Empfangs-Timeout in Millisekunden (0 = unbegrenzt warten).
        public extern void SetReceiveTimeout(int milliseconds);

        /// Schließt die Verbindung (idempotent).
        public extern void Close();
    }
}
