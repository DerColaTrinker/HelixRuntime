// Spiegelt eine Property aus den Metadaten eines Typs (wie
// System.Reflection.PropertyInfo in .NET).
//
// Konvention: Feld 0 = Typ-Handle, Feld 1 = Property-Index (von der VM gesetzt).
//
// Die Flags-Bitmaske: Bit 1 = Public, 16 = Static (Member-Flags) sowie
//   Bit 4 = hat Getter, Bit 8 = hat Setter (Reflection-spezifisch).
namespace System.Reflection
{
    public class PropertyInfo
    {
        private int typHandle;
        private int index;

        public extern string GetName();

        // Typverweis des Property-Typs.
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
        public bool HasGetter { get { return HatFlag(this.GetFlags(), 4); } }
        public bool HasSetter { get { return HatFlag(this.GetFlags(), 8); } }
    }
}
