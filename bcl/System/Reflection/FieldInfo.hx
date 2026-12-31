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

        // ---- Dokumentation und Attribute --------------------------------------

        // ///-Dokumentation des Feldess (ohne ///); "" wenn keine.
        public extern string GetDocumentation();

        // Anzahl der Attribute dieses Feldess.
        public extern int GetAttributeCount();

        // Attribut am Index (Name + Wert als Text).
        public extern AttributeInfo GetAttribute(int index);

        // ---- Bequeme HCS-Wrapper --------------------------------------------
        // Prüft ein Bit in der Flags-Bitmaske (bitweises Und).
        private static bool HasFlagBit(int flags, int bit)
        {
            return (flags & bit) != 0;
        }

        public bool IsPublic { get { return HasFlagBit(this.GetFlags(), 1); } }
        public bool IsStatic { get { return HasFlagBit(this.GetFlags(), 16); } }
        public bool IsReadOnly { get { return HasFlagBit(this.GetFlags(), 512); } }
        public bool IsConst { get { return HasFlagBit(this.GetFlags(), 1024); } }
    }
}
