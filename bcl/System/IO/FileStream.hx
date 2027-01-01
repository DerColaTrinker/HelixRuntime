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
            get { return this.Kann("CanRead"); }
        }

        public override bool CanWrite
        {
            get { return this.Kann("CanWrite"); }
        }

        public override bool CanSeek { get { return true; } }

        public override long Length
        {
            get { return this.LängeHolen(); }
        }

        public override long Position
        {
            get { return this.PositionHolen(); }
            set { this.Seek(value); }
        }

        public override int Read(byte[] puffer, int offset, int anzahl)
        {
            return this.LesenBytes(puffer, offset, anzahl);
        }

        public override void Write(byte[] puffer, int offset, int anzahl)
        {
            this.SchreibenBytes(puffer, offset, anzahl);
        }

        public override long Seek(long position)
        {
            return this.PositionSetzen(position);
        }

        /// Schließt die Datei; danach sind weitere Lese-/Schreibzugriffe Fehler.
        public override void Close()
        {
            this.HandleSchließen();
        }

        // ---- Externe Brücken zu den Intrinsics ---------------------------

        private extern bool Kann(string art);
        private extern long LängeHolen();
        private extern long PositionHolen();
        private extern long PositionSetzen(long position);
        private extern int LesenBytes(byte[] puffer, int offset, int anzahl);
        private extern void SchreibenBytes(byte[] puffer, int offset, int anzahl);
        private extern void HandleSchließen();
    }
}
