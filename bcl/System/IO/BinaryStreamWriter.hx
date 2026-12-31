// Schreibt typisierte Werte in einen Stream (Little-Endian, wie .NETs
// BinaryWriter). Strings erhalten ein int-Präfix mit der UTF-8-Bytelänge.
namespace System.IO
{
    public class BinaryStreamWriter : StreamWriter
    {
        public BinaryStreamWriter(Stream basis) : base(basis)
        {
        }

        // Ein Byte (0–255).
        public void WriteByteWert(int wert)
        {
            this.basis.WriteByte(wert);
        }

        // Ein bool (1 Byte: 1 = true, 0 = false).
        public void WriteBool(bool wert)
        {
            this.basis.WriteByte(wert ? 1 : 0);
        }

        // Ein Zeichen (UTF-8, 1–3 Bytes).
        public void WriteChar(char zeichen)
        {
            int c = zeichen;
            if (c < 0x80)
            {
                this.basis.WriteByte(c);
            }
            else if (c < 0x800)
            {
                this.basis.WriteByte(0xC0 | (c >> 6));
                this.basis.WriteByte(0x80 | (c & 0x3F));
            }
            else
            {
                this.basis.WriteByte(0xE0 | (c >> 12));
                this.basis.WriteByte(0x80 | ((c >> 6) & 0x3F));
                this.basis.WriteByte(0x80 | (c & 0x3F));
            }
        }

        // Ein int (4 Bytes little-endian, signiert).
        public void WriteInt(int wert)
        {
            this.basis.WriteByte(wert & 0xFF);
            this.basis.WriteByte((wert >> 8) & 0xFF);
            this.basis.WriteByte((wert >> 16) & 0xFF);
            this.basis.WriteByte((wert >> 24) & 0xFF);
        }

        // Ein long (8 Bytes little-endian, signiert).
        public void WriteLong(long wert)
        {
            for (int i = 0; i < 8; i++)
            {
                this.basis.WriteByte((int)(wert & 0xFF));
                wert = wert >> 8;   // signenerhaltend; die oberen Wiederholungen
                                    // fallen beim & 0xFF weg
            }
        }

        // Ein string: int-Präfix (UTF-8-Bytelänge) + UTF-8-Bytes.
        public void WriteString(string text)
        {
            // Erst die UTF-8-Bytes erzeugen, um die Länge zu kennen.
            byte[] daten = this.ToUtf8Bytes(text);
            this.WriteInt(daten.Length);
            this.basis.Write(daten, 0, daten.Length);
        }

        // Kodiert einen Text als UTF-8-Bytes (1–3 Bytes je Zeichen).
        private byte[] ToUtf8Bytes(string text)
        {
            // Obergrenze: 3 Bytes je Zeichen; dann auf die tatsächliche
            // Länge kürzen.
            byte[] puffer = new byte[text.Length * 3];
            int n = 0;
            for (int i = 0; i < text.Length; i++)
            {
                int c = text[i];
                if (c < 0x80)
                {
                    puffer[n] = c;
                    n = n + 1;
                }
                else if (c < 0x800)
                {
                    puffer[n] = 0xC0 | (c >> 6);
                    puffer[n + 1] = 0x80 | (c & 0x3F);
                    n = n + 2;
                }
                else
                {
                    puffer[n] = 0xE0 | (c >> 12);
                    puffer[n + 1] = 0x80 | ((c >> 6) & 0x3F);
                    puffer[n + 2] = 0x80 | (c & 0x3F);
                    n = n + 3;
                }
            }

            byte[] ergebnis = new byte[n];
            for (int j = 0; j < n; j++)
            {
                ergebnis[j] = puffer[j];
            }
            return ergebnis;
        }
    }
}
