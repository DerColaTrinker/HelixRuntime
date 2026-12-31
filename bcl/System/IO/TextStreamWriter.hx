// Schreibt Text in einen Stream (UTF-8-kodiert, 1–3 Bytes je Zeichen).
namespace System.IO
{
    public class TextStreamWriter : StreamWriter
    {
        public TextStreamWriter(Stream basis) : base(basis)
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
        public void WriteChar(char zeichen)
        {
            this.WriteEncodedChar(zeichen);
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
        private void WriteEncodedChar(char zeichen)
        {
            int c = zeichen;                       // char -> int
            if (c < 0x80)
            {
                this.basis.WriteByte(c);           // 0xxxxxxx
            }
            else if (c < 0x800)
            {
                this.basis.WriteByte(0xC0 | (c >> 6));       // 110xxxxx
                this.basis.WriteByte(0x80 | (c & 0x3F));     // 10xxxxxx
            }
            else
            {
                this.basis.WriteByte(0xE0 | (c >> 12));      // 1110xxxx
                this.basis.WriteByte(0x80 | ((c >> 6) & 0x3F));
                this.basis.WriteByte(0x80 | (c & 0x3F));
            }
        }
    }
}
