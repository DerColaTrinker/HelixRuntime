// Schreibt typisierte Werte in einen Stream (Little-Endian, wie .NETs
// BinaryWriter). Strings erhalten ein int-Präfix mit der UTF-8-Bytelänge.
namespace System.IO
{
    public class BinaryStreamWriter : StreamWriter
    {
        public BinaryStreamWriter(Stream baseStream) : base(baseStream)
        {
        }

        // Ein Byte (0–255).
        public void writeByteValue(int value)
        {
            this.baseStream.WriteByte(value);
        }

        // Ein bool (1 Byte: 1 = true, 0 = false).
        public void WriteBool(bool value)
        {
            this.baseStream.WriteByte(value ? 1 : 0);
        }

        // Ein Zeichen (UTF-8, 1–3 Bytes).
        public void WriteChar(char character)
        {
            int c = character;
            if (c < 0x80)
            {
                this.baseStream.WriteByte(c);
            }
            else if (c < 0x800)
            {
                this.baseStream.WriteByte(0xC0 | (c >> 6));
                this.baseStream.WriteByte(0x80 | (c & 0x3F));
            }
            else
            {
                this.baseStream.WriteByte(0xE0 | (c >> 12));
                this.baseStream.WriteByte(0x80 | ((c >> 6) & 0x3F));
                this.baseStream.WriteByte(0x80 | (c & 0x3F));
            }
        }

        // Ein int (4 Bytes little-endian, signiert).
        public void WriteInt(int value)
        {
            this.baseStream.WriteByte(value & 0xFF);
            this.baseStream.WriteByte((value >> 8) & 0xFF);
            this.baseStream.WriteByte((value >> 16) & 0xFF);
            this.baseStream.WriteByte((value >> 24) & 0xFF);
        }

        // Ein long (8 Bytes little-endian, signiert).
        public void WriteLong(long value)
        {
            for (int i = 0; i < 8; i++)
            {
                this.baseStream.WriteByte((int)(value & 0xFF));
                value = value >> 8;   // signenerhaltend; die oberen Wiederholungen
                                    // fallen beim & 0xFF weg
            }
        }

        // Ein string: int-Präfix (UTF-8-Bytelänge) + UTF-8-Bytes.
        public void WriteString(string text)
        {
            // Erst die UTF-8-Bytes erzeugen, um die Länge zu kennen.
            byte[] data = this.ToUtf8Bytes(text);
            this.WriteInt(data.Length);
            this.baseStream.Write(data, 0, data.Length);
        }

        // Kodiert einen Text als UTF-8-Bytes (1–3 Bytes je Zeichen).
        private byte[] ToUtf8Bytes(string text)
        {
            // Obergrenze: 3 Bytes je Zeichen; dann auf die tatsächliche
            // Länge kürzen.
            byte[] buffer = new byte[text.Length * 3];
            int n = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int c = text[i];
                if (c < 0x80)
                {
                    buffer[n] = c;
                    n = n + 1;
                }
                else if (c < 0x800)
                {
                    buffer[n] = 0xC0 | (c >> 6);
                    buffer[n + 1] = 0x80 | (c & 0x3F);
                    n = n + 2;
                }
                else
                {
                    buffer[n] = 0xE0 | (c >> 12);
                    buffer[n + 1] = 0x80 | ((c >> 6) & 0x3F);
                    buffer[n + 2] = 0x80 | (c & 0x3F);
                    n = n + 3;
                }
            }

            byte[] result = new byte[n];
            for (int j = 0; j < n; j++)
            {
                result[j] = buffer[j];
            }
            return result;
        }
    }
}
