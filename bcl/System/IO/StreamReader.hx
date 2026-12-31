// Basis aller Leser: hält den zugrunde liegenden Stream und schließt ihn mit.
// Die konkreten Leser (TextStreamReader, BinaryStreamReader) bauen daraus
// Zeichen, Zeilen und typisierte Werte.
namespace System.IO
{
    public abstract class StreamReader
    {
        protected Stream basis;

        protected StreamReader(Stream basis)
        {
            this.basis = basis;
        }

        // Der zugrunde liegende Stream.
        public Stream BasisStream
        {
            get { return this.basis; }
        }

        // Ein einzelnes Byte; -1 = Ende.
        public int ReadByte()
        {
            return this.basis.ReadByte();
        }

        public virtual void Close()
        {
            this.basis.Close();
        }
    }
}
