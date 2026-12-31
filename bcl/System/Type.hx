// Repräsentiert einen Laufzeit-Typ. Die VM erzeugt Instanzen dieser Klasse
// über den Intrinsic "System.Object::GetType" (Konvention: Feld 0 = Typname).
namespace System
{
    public class Type
    {
        private string name;

        public string Name
        {
            get { return this.name; }
        }
    }
}
