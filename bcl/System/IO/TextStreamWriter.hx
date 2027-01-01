// Schreibt Text in einen Stream (UTF-8-kodiert, 1–3 Bytes je Zeichen).
namespace System.IO
{
    public class TextStreamWriter : StreamWriter
    {
        public TextStreamWriter(Stream baseStream) : base(baseStream)
        {
        }

        // Text schreiben (ohne Zeilenende).
        public void Write(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                this.WriteEncodedChar(text[i]);
            }
        }

        // Einzelnes Zeichen schreiben.
        public void WriteChar(char character)
        {
            this.WriteEncodedChar(character);
        }

        // Text + Zeilenende (\n).
        public void WriteLine(string text)
        {
            this.Write(text);
            this.Write("\n");
        }

        // Nur das Zeilenende.
        public void WriteLine()
        {
            this.Write("\n");
        }

        // Kodiert ein Zeichen als 1–3 UTF-8-Bytes und schreibt sie.
        private void WriteEncodedChar(char character)
        {
            int c = character;                       // char -> int
            if (c < 0x80)
            {
                this.baseStream.WriteByte(c);           // 0xxxxxxx
            }
            else if (c < 0x800)
            {
                this.baseStream.WriteByte(0xC0 | (c >> 6));       // 110xxxxx
                this.baseStream.WriteByte(0x80 | (c & 0x3F));     // 10xxxxxx
            }
            else
            {
                this.baseStream.WriteByte(0xE0 | (c >> 12));      // 1110xxxx
                this.baseStream.WriteByte(0x80 | ((c >> 6) & 0x3F));
                this.baseStream.WriteByte(0x80 | (c & 0x3F));
            }
        }
    }
}
