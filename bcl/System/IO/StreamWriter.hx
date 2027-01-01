// Basis aller Schreiber: hält den zugrunde liegenden Stream und schließt ihn mit.
namespace System.IO
{
    public abstract class StreamWriter
    {
        protected Stream baseStream;

        protected StreamWriter(Stream baseStream)
        {
            this.baseStream = baseStream;
        }

        // Der zugrunde liegende Stream.
        public Stream BaseStream
        {
            get { return this.baseStream; }
        }

        public virtual void Close()
        {
            this.baseStream.Close();
        }
    }
}
