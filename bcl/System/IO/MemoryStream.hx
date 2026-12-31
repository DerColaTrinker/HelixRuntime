// Ein Stream im Speicher: wachsendes byte[]-Array mit Position.
// Ideal für Tests, Zwischenpuffer und alles, was Dateien ersetzt.
namespace System.IO
{
    public class MemoryStream : Stream
    {
        private byte[] daten;       // Puffer (kann größer als "laenge" sein)
        private int laenge;         // Anzahl genutzter Bytes
        private int position;       // aktuelle Lese-/Schreibposition

        public MemoryStream()
        {
            this.daten = new byte[16];
            this.laenge = 0;
            this.position = 0;
        }

        // Startet mit einer Kopie der gegebenen Bytes.
        public MemoryStream(byte[] startDaten)
        {
            this.daten = new byte[startDaten.Length];
            for (int i = 0; i < startDaten.Length; i++)
            {
                this.daten[i] = startDaten[i];
            }
            this.laenge = startDaten.Length;
            this.position = 0;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override long Length { get { return this.laenge; } }
        public override long Position
        {
            get { return this.position; }
            set { this.Seek(value); }
        }

        public override long Seek(long position)
        {
            if (position < 0 || position > this.laenge)
            {
                throw new IOException("Seek-Position liegt außerhalb des Streams.");
            }
            this.position = (int)position;
            return position;
        }

        public override int Read(byte[] puffer, int offset, int anzahl)
        {
            int verfuegbar = this.laenge - this.position;
            if (verfuegbar <= 0) { return 0; }
            int n = anzahl < verfuegbar ? anzahl : verfuegbar;
            for (int i = 0; i < n; i++)
            {
                puffer[offset + i] = this.daten[this.position + i];
            }
            this.position = this.position + n;
            return n;
        }

        public override void Write(byte[] puffer, int offset, int anzahl)
        {
            this.EnsureCapacity(this.position + anzahl);
            for (int i = 0; i < anzahl; i++)
            {
                this.daten[this.position + i] = puffer[offset + i];
            }
            this.position = this.position + anzahl;
            if (this.position > this.laenge) { this.laenge = this.position; }
        }

        // Der bisher geschriebene Inhalt als Kopie (z. B. zum Weiterreichen).
        public byte[] ToArray()
        {
            byte[] kopie = new byte[this.laenge];
            for (int i = 0; i < this.laenge; i++)
            {
                kopie[i] = this.daten[i];
            }
            return kopie;
        }

        // Verwirft alle Daten und setzt Position/Länge auf 0.
        public void SetLength(long laenge)
        {
            if (laenge < 0) { throw new IOException("Länge kann nicht negativ sein."); }
            this.EnsureCapacity((int)laenge);
            this.laenge = (int)laenge;
            if (this.position > this.laenge) { this.position = this.laenge; }
        }

        // Stellt sicher, dass der Puffer mindestens "mindestLaenge" Bytes fasst
        // (Verdoppeln bis es passt, dann umkopieren).
        private void EnsureCapacity(int mindestLaenge)
        {
            if (mindestLaenge <= this.daten.Length) { return; }
            int neu = this.daten.Length;
            while (neu < mindestLaenge) { neu = neu * 2; }
            byte[] groesser = new byte[neu];
            for (int i = 0; i < this.laenge; i++)
            {
                groesser[i] = this.daten[i];
            }
            this.daten = groesser;
        }
    }
}
