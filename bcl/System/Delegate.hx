// System.Delegate ist die Basisklasse aller Delegat-Typen ("delegate int ...").
// Jede delegate-Deklaration erbt implizit von ihr; die VM hält Delegat-Werte
// als Paar (Empfänger, Methode) – diese Klasse macht die Informationen
// zugänglich, ohne dass die VM neue Sprachmittel braucht.
//
// Verwendung:
//   Rechner add = Werkzeuge.Addiere;
//   Console.WriteLine(add.GetName());    // "Addiere"
//   Console.WriteLine(add);              // "delegate: Addiere"
namespace System
{
    public abstract class Delegate
    {
        // Name der Methode, auf die der Delegat zeigt.
        public extern string GetName();

        // Empfänger einer Instanzmethode (null bei statischen Methoden).
        public extern object GetTarget();

        // "delegate: Methodenname".
        public override extern string ToString();
    }
}
