// Liest typisierte Werte aus einem Stream (Little-Endian, wie .NETs
// BinaryReader). Strings sind mit ihrer UTF-8-Byte-Länge vorangestellt.
namespace System.IO
{
    public class BinaryStreamReader : StreamReader
    {
        public BinaryStreamReader(Stream baseStream) : base(baseStream)
        {
        }

        // Ein Byte (0–255); -1 = Ende.
        public int readByteValue()
        {
            return this.baseStream.ReadByte();
        }

        // Ein bool (1 Byte: 0 = false, sonst true).
        public bool ReadBool()
        {
            return this.baseStream.ReadByte() != 0;
        }

        // Ein Zeichen (UTF-8, 1–3 Bytes) als int; -1 = Ende.
        public int ReadChar()
        {
            int first = this.baseStream.ReadByte();
            if (first < 0) { return -1; }
            if ((first & 0x80) == 0) { return first; }
            if ((first & 0xE0) == 0xC0)
            {
                int b2 = this.baseStream.ReadByte();
                if (b2 < 0) { return -1; }
                return ((first & 0x1F) << 6) | (b2 & 0x3F);
            }
            if ((first & 0xF0) == 0xE0)
            {
                int b2 = this.baseStream.ReadByte();
                int b3 = this.baseStream.ReadByte();
                if (b2 < 0 || b3 < 0) { return -1; }
                return ((first & 0x0F) << 12) | ((b2 & 0x3F) << 6) | (b3 & 0x3F);
            }
            return 0xFFFD;
        }

        // Ein int (4 Bytes little-endian, signiert).
        public int ReadInt()
        {
            int b0 = this.baseStream.ReadByte();
            int b1 = this.baseStream.ReadByte();
            int b2 = this.baseStream.ReadByte();
            int b3 = this.baseStream.ReadByte();
            if (b0 < 0 || b1 < 0 || b2 < 0 || b3 < 0)
            {
                throw new IOException("Unerwartetes Ende des Streams.");
            }
            // Top-Byte signiert, dann niedrige Bytes hineinodern – so bleibt
            // der Zwei-Komplement-Wert korrekt (kein 2^32-Überlauf).
            int hoch = b3 < 128 ? b3 : b3 - 256;
            return (hoch << 24) | (b2 << 16) | (b1 << 8) | b0;
        }

        // Ein long (8 Bytes little-endian, signiert).
        public long ReadLong()
        {
            // Erst alle 8 Bytes lesen (b0 kommt zuerst), dann b7 als
            // Vorzeichen-Byte verwenden und von oben nach unten zusammen-
            // setzen – spiegelbildlich zu WriteLong.
            int[] bytes = new int[8];
            for (int i = 0; i < 8; i++)
            {
                int b = this.baseStream.ReadByte();
                if (b < 0) { throw new IOException("Unerwartetes Ende des Streams."); }
                bytes[i] = b;
            }
            long hoch = bytes[7];
            if (hoch >= 128) { hoch = hoch - 256; }
            long value = hoch;
            for (int i = 6; i >= 0; i--)
            {
                value = (value << 8) | bytes[i];
            }
            return value;
        }

        // Ein string: int-Präfix (UTF-8-Bytelänge) + genau so viele Bytes.
        public string ReadString()
        {
            int length = this.ReadInt();
            if (length < 0) { throw new IOException("Ungültige String-Länge im Stream."); }

            // Erst die Bytes vollständig lesen (Bytelänge, NICHT Zeichenanzahl!).
            byte[] data = new byte[length];
            int read = 0;
            while (read < length)
            {
                int n = this.baseStream.Read(data, read, length - read);
                if (n == 0) { throw new IOException("Unerwartetes Ende des Streams."); }
                read = read + n;
            }

            // UTF-8 dekodieren (1–3 Bytes je Zeichen).
            StringBuilder sb = new StringBuilder();
            int i = 0;
            while (i < length)
            {
                int b0 = data[i];
                if ((b0 & 0x80) == 0)
                {
                    sb.Append((char)b0);
                    i = i + 1;
                }
                else if ((b0 & 0xE0) == 0xC0)
                {
                    sb.Append((char)(((b0 & 0x1F) << 6) | (data[i + 1] & 0x3F)));
                    i = i + 2;
                }
                else
                {
                    sb.Append((char)(((b0 & 0x0F) << 12) | ((data[i + 1] & 0x3F) << 6) | (data[i + 2] & 0x3F)));
                    i = i + 3;
                }
            }
            return sb.ToString();
        }
    }
}
