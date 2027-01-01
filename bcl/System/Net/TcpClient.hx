// TCP-Client: baut die Verbindung auf und liefert einen NetworkStream
// für die Kommunikation (Textleser/Schreiber oder rohe Bytes).
//
//   using (TcpClient client = new TcpClient("localhost", 8080))
//   {
//       NetworkStream stream = client.GetStream();
//       TextStreamWriter writer = new TextStreamWriter(stream);
//       writer.WriteLine("Hallo");
//   }
using System.IO;

namespace System.Net
{
    public class TcpClient
    {
        private Socket socket;

        public TcpClient(string host, int port)
        {
            this.socket = Socket.Connect(host, port);
        }

        // Für TcpListener.AcceptTcpClient (bereits verbundener Socket).
        public TcpClient(Socket socket)
        {
            this.socket = socket;
        }

        /// Der Stream der Verbindung (lesen und schreiben).
        public NetworkStream GetStream()
        {
            return new NetworkStream(this.socket);
        }

        /// Setzt das Empfangs-Timeout in Millisekunden (0 = unbegrenzt).
        public void SetReceiveTimeout(int milliseconds)
        {
            this.socket.SetReceiveTimeout(milliseconds);
        }

        /// Schließt die Verbindung.
        public void Close()
        {
            this.socket.Close();
        }
    }
}
