// Ein Stream auf einer TCP-Verbindung. Kein Seek, keine bekannte Länge —
// Lesen blockiert, bis Bytes ankommen (0 = die Gegenseite hat geschlossen).
// Weil der Textleser byte-weise ohne Vorausblick liest, dürfen
// TextStreamReader (Zeilen) und rohe Read-Aufrufe (Körper) denselben
// NetworkStream teilen — das nutzt der HttpClient für Kopfzeilen + Körper.
using System.Net;

namespace System.IO
{
    public class NetworkStream : Stream
    {
        private Socket socket;

        public NetworkStream(Socket socket)
        {
            this.socket = socket;
        }

        public override bool CanRead { get { return true; } }

        public override bool CanWrite { get { return true; } }

        public override bool CanSeek { get { return false; } }

        public override long Length
        {
            get { throw new InvalidOperationException("Ein NetworkStream hat keine bekannte Länge."); }
        }

        public override long Position
        {
            get { throw new InvalidOperationException("Ein NetworkStream hat keine Position."); }
            set { throw new InvalidOperationException("Ein NetworkStream hat keine Position."); }
        }

        public override long Seek(long position)
        {
            throw new InvalidOperationException("In einem NetworkStream kann nicht gesucht werden.");
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return this.socket.Receive(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            this.socket.Send(buffer, offset, count);
        }

        public override void Close()
        {
            this.socket.Close();
        }
    }
}
