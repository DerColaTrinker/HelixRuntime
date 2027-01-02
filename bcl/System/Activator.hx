// Erzeugt Instanzen zur Laufzeit — das .NET-Activator-Äquivalent. Die
// eigentliche Arbeit (Typ auflösen, Instanz allokieren, passenden
// Konstruktor finden und ausführen) liegt als Intrinsic in der VM. Die
// generische Form CreateInstance<T>(...) löst der BINDER zur Compile-Zeit
// auf: Er backt den vollen Typnamen als Literal ein (Generics sind
// typgelöscht — zur Laufzeit gibt es kein T) und gibt den Zieltyp als
// Ergebnis-Typ an.
namespace System
{
    /// <summary>Erzeugt Instanzen zur Laufzeit — nach Typname oder als CreateInstance&lt;T&gt;(...).</summary>
    public static class Activator
    {
        /// <summary>Erzeugt eine Instanz über den parameterlosen Konstruktor ("Demo.Invoice", "System.Text.StringBuilder").</summary>
        public static extern object CreateInstance(string typeName);

        /// <summary>Erzeugt eine Instanz über den Konstruktor, der zu den Argumenten passt (Anzahl, Reihenfolge und Typen müssen passen).</summary>
        public static extern object CreateInstance(string typeName, params object[] args);
    }
}
