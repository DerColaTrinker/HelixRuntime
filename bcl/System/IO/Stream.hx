// Die Basisklasse aller Streams: eine geordnete Folge von Bytes.
// Konkrete Streams (MemoryStream, später FileStream) legen fest, WO die
// Bytes liegen; die Leser/Schreiber (Text*/Binary*) legen fest, WIE daraus
// Werte werden.
//
// Konvention wie in .NET: Read liefert die Anzahl gelesener Bytes,
// 0 bedeutet "keine Daten mehr". ReadByte liefert -1 am Ende.
namespace System.IO
{
    public abstract class Stream
    {
        // Liest bis zu "anzahl" Bytes in den Puffer (ab "offset") und
        // liefert die Anzahl tatsächlich gelesener Bytes (0 = Ende).
        public abstract int Read(byte[] buffer, int offset, int count);

        // Schreibt "anzahl" Bytes aus dem Puffer (ab "offset").
        public abstract void Write(byte[] buffer, int offset, int count);

        // Setzt die Position im Stream (nur bei CanSeek = true).
        public abstract long Seek(long position);

        public abstract bool CanRead { get; }
        public abstract bool CanWrite { get; }
        public abstract bool CanSeek { get; }
        public abstract long Length { get; }
        public abstract long Position { get; set; }

        // Ein einzelnes Byte lesen; -1 = Ende des Streams.
        public int ReadByte()
        {
            byte[] eins = new byte[1];
            int n = this.Read(eins, 0, 1);
            if (n == 0) { return -1; }
            return eins[0];
        }

        // Ein einzelnes Byte schreiben (Werte werden auf 0..255 beschnitten).
        public void WriteByte(int value)
        {
            byte[] eins = new byte[1];
            eins[0] = value & 0xFF;
            this.Write(eins, 0, 1);
        }

        // Schließt den Stream (Ressourcen freigeben). Standard: nichts.
        public virtual void Close()
        {
        }
    }
}
