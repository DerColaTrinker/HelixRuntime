// Brücke zu den Generator-Intrinsics: Start friert einen frischen Frame für
// den Iterator-Rumpf ein (Handle), Resume setzt ihn fort bis zum nächsten
// yield (Element -> Feld 1 des Enumerators) oder bis zum Ende (false).
namespace System.Linq
{
    public static class Generators
    {
        /// Startet einen Durchlauf des Generators (frischer eingefrorener Frame).
        public static extern int Start(object sequence);

        /// Setzt den Iterator fort; das Element landet im Current-Feld.
        public static extern bool Resume(object enumerator);
    }
}
