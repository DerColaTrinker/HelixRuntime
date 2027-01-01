// TCP-Server: bindet einen Port und liefert bei AcceptTcpClient eine
// verbundene TcpClient-Instanz. Port 0 lässt das System einen freien Port
// wählen — der tatsächlich gebundene Port steht dann in Port.
namespace System.Net
{
    public class TcpListener
    {
        private Socket socket;

        public TcpListener(int port)
        {
            this.socket = Socket.Listen(port);
        }

        /// Der tatsächlich gebundene Port (wichtig bei Port 0).
        public int Port
        {
            get { return this.socket.LocalPort(); }
        }

        /// Blockiert, bis eine Verbindung eingeht.
        public TcpClient AcceptTcpClient()
        {
            return new TcpClient(this.socket.Accept());
        }

        /// Schließt den Listen-Socket (bestehende Verbindungen bleiben offen).
        public void Stop()
        {
            this.socket.Close();
        }
    }
}
