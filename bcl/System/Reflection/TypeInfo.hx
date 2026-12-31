// Spiegelt die Metadaten eines Typs aus einem Package (wie
// System.Type / System.Reflection.TypeInfo in .NET).
//
// Konvention: Feld 0 = internes Typ-Handle (von der VM gesetzt).
//
// Die Flags-Getter lesen ein Bitmaske (rohe Typ-Flags aus dem Archiv):
//   1 = Public, 2 = Internal, 4 = Abstract, 8 = Sealed, 16 = Static,
//   32 = Enum, 64 = Interface, 128 = Struct, 256 = Delegate
namespace System.Reflection
{
    public class TypeInfo
    {
        private int handle;

        // Voll qualifizierter Name, z. B. "Demo.Punkt" oder "System.Collections.List<T>".
        public extern string GetFullName();

        // Voll qualifizierter Name der Basisklasse ("" bei Wurzeltypen).
        public extern string GetBaseTypeName();

        // Rohe Typ-Flags als Bitmaske (siehe Tabelle oben).
        public extern int GetFlags();

        // Anzahl der direkt implementierten Interfaces.
        public extern int GetInterfaceCount();

        // Name des Interfaces am Index.
        public extern string GetInterfaceName(int index);

        // ---- Felder ------------------------------------------------------
        public extern int GetFieldCount();
        public extern string GetFieldName(int index);
        public extern string GetFieldTypeName(int index);
        public extern int GetFieldFlags(int index);

        // ---- Methoden (inkl. Konstruktoren und Accessoren) ----------------
        public extern int GetMethodCount();
        public extern string GetMethodName(int index);
        public extern string GetMethodReturnTypeName(int index);
        public extern int GetMethodFlags(int index);
        public extern int GetMethodParameterCount(int index);
        public extern string GetMethodParameterTypeName(int index, int parameterIndex);

        // ---- Properties ----------------------------------------------------
        public extern int GetPropertyCount();
        public extern string GetPropertyName(int index);
        public extern string GetPropertyTypeName(int index);
        public extern int GetPropertyFlags(int index);

        // ---- Wrapper-Objekte ------------------------------------------------
        public extern MethodInfo GetMethod(int index);
        public extern FieldInfo GetField(int index);
        public extern PropertyInfo GetProperty(int index);

        // ---- Dokumentation und Attribute --------------------------------------

        // ///-Dokumentation des Typss (ohne ///); "" wenn keine.
        public extern string GetDocumentation();

        // Anzahl der Attribute dieses Typss.
        public extern int GetAttributeCount();

        // Attribut am Index (Name + Wert als Text).
        public extern AttributeInfo GetAttribute(int index);

        // ---- Bequeme HCS-Wrapper --------------------------------------------

        // Prüft ein Bit in der Flags-Bitmaske (bitweises Und).
        private static bool HasFlagBit(int flags, int bit)
        {
            return (flags & bit) != 0;
        }

        // Einfacher Name: "Demo.Punkt" -> "Punkt".
        public string Name
        {
            get
            {
                string voll = this.GetFullName();
                int letzterPunkt = -1;
                for (int i = 0; i < voll.Length; i++)
                {
                    if (voll[i] == '.') { letzterPunkt = i; }
                }
                if (letzterPunkt >= 0) { return voll.Substring(letzterPunkt + 1); }
                return voll;
            }
        }

        public bool IsPublic { get { return HasFlagBit(this.GetFlags(), 1); } }
        public bool IsAbstract { get { return HasFlagBit(this.GetFlags(), 4); } }
        public bool IsSealed { get { return HasFlagBit(this.GetFlags(), 8); } }
        public bool IsEnum { get { return HasFlagBit(this.GetFlags(), 32); } }
        public bool IsInterface { get { return HasFlagBit(this.GetFlags(), 64); } }
        public bool IsStruct { get { return HasFlagBit(this.GetFlags(), 128); } }
        public bool IsDelegate { get { return HasFlagBit(this.GetFlags(), 256); } }

        // Klassen sind Referenztypen: weder Interface, enum, struct noch delegate.
        public bool IsClass
        {
            get
            {
                return !this.IsInterface && !this.IsEnum && !this.IsStruct && !this.IsDelegate;
            }
        }

        // Generische Definition oder Instanz ("List<T>", "List<int>").
        public bool IsGeneric { get { return this.GetFullName().Contains("<"); } }

        // Alle Member als Arrays (die BCL kann sich beim Bootstrapen nicht
        // selbst referenzieren, daher keine List<T>).
        public MethodInfo[] GetMethods()
        {
            MethodInfo[] liste = new MethodInfo[this.GetMethodCount()];
            for (int i = 0; i < liste.Length; i++) { liste[i] = this.GetMethod(i); }
            return liste;
        }

        public FieldInfo[] GetFields()
        {
            FieldInfo[] liste = new FieldInfo[this.GetFieldCount()];
            for (int i = 0; i < liste.Length; i++) { liste[i] = this.GetField(i); }
            return liste;
        }

        public PropertyInfo[] GetProperties()
        {
            PropertyInfo[] liste = new PropertyInfo[this.GetPropertyCount()];
            for (int i = 0; i < liste.Length; i++) { liste[i] = this.GetProperty(i); }
            return liste;
        }
    }
}
