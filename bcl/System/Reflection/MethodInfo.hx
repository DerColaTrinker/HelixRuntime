// Spiegelt eine Methode aus den Metadaten eines Typs (wie
// System.Reflection.MethodInfo in .NET).
//
// Konvention: Feld 0 = Typ-Handle, Feld 1 = Methoden-Index (von der VM gesetzt).
//
// Die Flags-Bitmaske entspricht den Member-Flags des Archivs:
//   1 = Public, 2 = Private, 4 = Protected, 8 = Internal, 16 = Static,
//   32 = Virtual, 64 = Abstract, 128 = Override, 256 = Sealed,
//   512 = ReadOnly, 1024 = Const, 2048 = Extern, 4096 = Params
namespace System.Reflection
{
    public class MethodInfo
    {
        private int typHandle;
        private int index;

        // Name der Methode (Konstruktoren heißen ".ctor").
        public extern string GetName();

        // Typverweis des Rückgabetyps ("void" bei keinem Rückgabewert).
        public extern string GetReturnTypeName();

        // Anzahl der Parameter.
        public extern int GetParameterCount();

        // Typverweis des Parameters am Index.
        public extern string GetParameterTypeName(int index);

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
        public bool IsVirtual { get { return HatFlag(this.GetFlags(), 32); } }
        public bool IsAbstract { get { return HatFlag(this.GetFlags(), 64); } }
        public bool IsOverride { get { return HatFlag(this.GetFlags(), 128); } }
        public bool IsExtern { get { return HatFlag(this.GetFlags(), 2048); } }
        public bool IsParams { get { return HatFlag(this.GetFlags(), 4096); } }

        // Ist es ein Konstruktor?
        public bool IsConstructor { get { return this.GetName() == ".ctor"; } }
    }
}
