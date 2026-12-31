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

        // ---- Dokumentation und Attribute --------------------------------------

        // ///-Dokumentation des Propertiess (ohne ///); "" wenn keine.
        public extern string GetDocumentation();

        // Anzahl der Attribute dieses Propertiess.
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
        public bool HasGetter { get { return HasFlagBit(this.GetFlags(), 4); } }
        public bool HasSetter { get { return HasFlagBit(this.GetFlags(), 8); } }
    }
}
