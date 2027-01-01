// Ein Stream auf eine Datei: wird über File.OpenRead/OpenWrite erzeugt
// (die Intrinsics liefern eine Instanz mit dem Datei-Handle in Feld 0).
// Immer mit "using" verwenden, damit die Datei auch bei Ausnahmen
// geschlossen wird:
//
//   using (FileStream datei = File.OpenRead("daten.bin"))
//   {
//       BinaryStreamReader leser = new BinaryStreamReader(datei);
//       ...
//   }
using System;

namespace System.IO
{
    public class FileStream : Stream
    {
        private int handle;

        public override bool CanRead
        {
            get { return this.CanDo("CanRead"); }
        }

        public override bool CanWrite
        {
            get { return this.CanDo("CanWrite"); }
        }

        public override bool CanSeek { get { return true; } }

        public override long Length
        {
            get { return this.GetLength(); }
        }

        public override long Position
        {
            get { return this.GetPosition(); }
            set { this.Seek(value); }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return this.ReadBytes(buffer, offset, count);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            this.WriteBytes(buffer, offset, count);
        }

        public override long Seek(long position)
        {
            return this.SeekTo(position);
        }

        /// Schließt die Datei; danach sind weitere Lese-/Schreibzugriffe Fehler.
        public override void Close()
        {
            this.HandleSchließen();
        }

        // ---- Externe Brücken zu den Intrinsics ---------------------------

        private extern bool CanDo(string art);
        private extern long GetLength();
        private extern long GetPosition();
        private extern long SeekTo(long position);
        private extern int ReadBytes(byte[] buffer, int offset, int count);
        private extern void WriteBytes(byte[] buffer, int offset, int count);
        private extern void HandleSchließen();
    }
}
