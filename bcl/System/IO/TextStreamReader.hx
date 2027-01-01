// Liest Text aus einem Stream (UTF-8, zeilen- und zeichenweise).
// Ein "Text" ist für v1 eine Folge von char-Einheiten (UTF-16); der
// UTF-8-Decoder arbeitet pro Einheit – wie in .NET gilt: ReadLine liefert
// null am Ende des Streams.
namespace System.IO
{
    public class TextStreamReader : StreamReader
    {
        public TextStreamReader(Stream baseStream) : base(baseStream)
        {
        }

        // Ein Zeichen als int (-1 = Ende); dekodiert 1–3 UTF-8-Bytes.
        public int ReadChar()
        {
            int first = this.baseStream.ReadByte();
            if (first < 0) { return -1; }

            // 1 Byte (ASCII): 0xxxxxxx
            if ((first & 0x80) == 0) { return first; }

            // 2 Bytes: 110xxxxx 10xxxxxx
            if ((first & 0xE0) == 0xC0)
            {
                int b2 = this.baseStream.ReadByte();
                if (b2 < 0) { return -1; }
                return ((first & 0x1F) << 6) | (b2 & 0x3F);
            }

            // 3 Bytes: 1110xxxx 10xxxxxx 10xxxxxx
            if ((first & 0xF0) == 0xE0)
            {
                int b2 = this.baseStream.ReadByte();
                int b3 = this.baseStream.ReadByte();
                if (b2 < 0 || b3 < 0) { return -1; }
                return ((first & 0x0F) << 12) | ((b2 & 0x3F) << 6) | (b3 & 0x3F);
            }

            // Ungültige Sequenz: Ersatzzeichen.
            return 0xFFFD;
        }

        // Eine Zeile (ohne Zeilenende); null = Ende des Streams.
        // Sowohl "\n" als auch "\r\n" werden erkannt.
        public string ReadLine()
        {
            StringBuilder sb = new StringBuilder();
            bool read = false;
            while (true)
            {
                int z = this.ReadChar();
                if (z < 0) { break; }                 // Stream-Ende
                read = true;
                if (z == 10) { break; }               // \n – Zeilenende
                if (z == 13) { continue; }            // \r übergehen
                sb.Append((char)z);
            }
            if (!read) { return null; }
            return sb.ToString();
        }

        // Der gesamte Rest des Streams als Text.
        public string ReadAll()
        {
            StringBuilder sb = new StringBuilder();
            while (true)
            {
                int z = this.ReadChar();
                if (z < 0) { break; }
                sb.Append((char)z);
            }
            return sb.ToString();
        }
    }
}
