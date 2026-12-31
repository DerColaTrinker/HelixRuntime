// Spiegelt ein Feld aus den Metadaten eines Typs (wie
// System.Reflection.FieldInfo in .NET).
//
// Konvention: Feld 0 = Typ-Handle, Feld 1 = Feld-Index (von der VM gesetzt).
//
// Die Flags-Bitmaske entspricht den Member-Flags des Archivs:
//   1 = Public, 2 = Private, 4 = Protected, 8 = Internal, 16 = Static,
//   512 = ReadOnly, 1024 = Const
namespace System.Reflection
{
    public class FieldInfo
    {
        private int typHandle;
        private int index;

        public extern string GetName();

        // Typverweis des Feldtyps (z. B. "int", "string", "Demo.Punkt").
        public extern string GetTypeName();

        // Rohe Flags-Bitmaske (siehe Tabelle oben).
        public extern int GetFlags();

        // ---- Bequeme HCS-Wrapper --------------------------------------------
        // Prüft ein Bit in der Flags-Bitmaske. HCS kennt (noch) keine
        // bitweisen Operatoren (&, |) – daher Arithmetik:
        // Bit mit Wert 2^N ist genau dann gesetzt, wenn (flags / 2^N) % 2 == 1.
        private static bool HatFlag(int flags, int bit)
        {
            return (flags / bit) % 2 == 1;
        }

        public bool IsPublic { get { return HatFlag(this.GetFlags(), 1); } }
        public bool IsStatic { get { return HatFlag(this.GetFlags(), 16); } }
        public bool IsReadOnly { get { return HatFlag(this.GetFlags(), 512); } }
        public bool IsConst { get { return HatFlag(this.GetFlags(), 1024); } }
    }
}
