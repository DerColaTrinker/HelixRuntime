// Basis aller Leser: hält den zugrunde liegenden Stream und schließt ihn mit.
// Die konkreten Leser (TextStreamReader, BinaryStreamReader) bauen daraus
// Zeichen, Zeilen und typisierte Werte.
namespace System.IO
{
    public abstract class StreamReader
    {
        protected Stream baseStream;

        protected StreamReader(Stream baseStream)
        {
            this.baseStream = baseStream;
        }

        // Der zugrunde liegende Stream.
        public Stream BaseStream
        {
            get { return this.baseStream; }
        }

        // Ein einzelnes Byte; -1 = Ende.
        public int ReadByte()
        {
            return this.baseStream.ReadByte();
        }

        public virtual void Close()
        {
            this.baseStream.Close();
        }
    }
}
