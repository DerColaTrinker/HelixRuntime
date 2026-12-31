// System.Object ist die Wurzel der Vererbungshierarchie in HCS.
// Jede Klasse, die keine Basisklasse angibt, erbt implizit von Object.
//
// ToString und Equals sind hier in HCS implementiert – nur GetType braucht
// die VM (sie kennt die Laufzeit-Typen). ToString nutzt genau das:
// der Typname kommt aus dem Type-Objekt der VM.
namespace System
{
    public class Object
    {
        public virtual string ToString()
        {
            return this.GetType().Name;
        }

        public virtual bool Equals(object other)
        {
            return this == other;
        }

        // Liefert ein System.Type-Objekt der VM (Intrinsic).
        public extern Type GetType();
    }
}
