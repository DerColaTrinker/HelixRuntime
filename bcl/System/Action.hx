// Delegates für Aktionen (Rückgabetyp void) – wie in .NET.
// Entwickler nutzen sie für Callbacks und Ereignis-Handler:
//
//   Action meldung = KonsolenWarnung;        // Methodengruppe
//   Action<string> drucke = Console.WriteLine;
//   drucke("Hallo");
namespace System
{
    // Nimmt keine Argumente und liefert nichts.
    public delegate void Action();

    // Nimmt ein Argument vom Typ T.
    public delegate void Action<T>(T obj);

    // Nimmt zwei Argumente (T1, T2).
    public delegate void Action<T1, T2>(T1 arg1, T2 arg2);
}
