// Ein Stream im Speicher: wachsendes byte[]-Array mit Position.
// Ideal für Tests, Zwischenpuffer und all, was Dateien ersetzt.
namespace System.IO
{
    public class MemoryStream : Stream
    {
        private byte[] data;       // Puffer (kann größer als "laenge" sein)
        private int length;         // Anzahl genutzter Bytes
        private int position;       // aktuelle Lese-/Schreibposition

        public MemoryStream()
        {
            this.data = new byte[16];
            this.length = 0;
            this.position = 0;
        }

        // Startet mit einer Kopie der gegebenen Bytes.
        public MemoryStream(byte[] startDaten)
        {
            this.data = new byte[startDaten.Length];
            for (int i = 0; i < startDaten.Length; i++)
            {
                this.data[i] = startDaten[i];
            }
            this.length = startDaten.Length;
            this.position = 0;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override long Length { get { return this.length; } }
        public override long Position
        {
            get { return this.position; }
            set { this.Seek(value); }
        }

        public override long Seek(long position)
        {
            if (position < 0 || position > this.length)
            {
                throw new IOException("Seek-Position liegt außerhalb des Streams.");
            }
            this.position = (int)position;
            return position;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int verfuegbar = this.length - this.position;
            if (verfuegbar <= 0) { return 0; }
            int n = count < verfuegbar ? count : verfuegbar;
            for (int i = 0; i < n; i++)
            {
                buffer[offset + i] = this.data[this.position + i];
            }
            this.position = this.position + n;
            return n;
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            this.EnsureCapacity(this.position + count);
            for (int i = 0; i < count; i++)
            {
                this.data[this.position + i] = buffer[offset + i];
            }
            this.position = this.position + count;
            if (this.position > this.length) { this.length = this.position; }
        }

        // Der bisher geschriebene Inhalt als Kopie (z. B. zum Weiterreichen).
        public byte[] ToArray()
        {
            byte[] kopie = new byte[this.length];
            for (int i = 0; i < this.length; i++)
            {
                kopie[i] = this.data[i];
            }
            return kopie;
        }

        // Verwirft alle Daten und setzt Position/Länge auf 0.
        public void SetLength(long length)
        {
            if (length < 0) { throw new IOException("Länge kann nicht negativ sein."); }
            this.EnsureCapacity((int)length);
            this.length = (int)length;
            if (this.position > this.length) { this.position = this.length; }
        }

        // Stellt sicher, dass der Puffer mindestens "mindestLaenge" Bytes fasst
        // (Verdoppeln bis es passt, dann umkopieren).
        private void EnsureCapacity(int mindestLaenge)
        {
            if (mindestLaenge <= this.data.Length) { return; }
            int newBuffer = this.data.Length;
            while (newBuffer < mindestLaenge) { newBuffer = newBuffer * 2; }
            byte[] groesser = new byte[newBuffer];
            for (int i = 0; i < this.length; i++)
            {
                groesser[i] = this.data[i];
            }
            this.data = groesser;
        }
    }
}
