// Basis aller Schreiber: hält den zugrunde liegenden Stream und schließt ihn mit.
namespace System.IO
{
    public abstract class StreamWriter
    {
        protected Stream basis;

        protected StreamWriter(Stream basis)
        {
            this.basis = basis;
        }

        // Der zugrunde liegende Stream.
        public Stream BasisStream
        {
            get { return this.basis; }
        }

        public virtual void Close()
        {
            this.basis.Close();
        }
    }
}
