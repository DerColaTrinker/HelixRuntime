// Delegates mit Rückgabewert – wie in .NET.
// Entwickler nutzen sie für Berechnungen, Selektoren und Prädikate:
//
//   Func<int, int> verdoppeln = Verdopple;
//   int x = verdoppeln(21);                  // 42
//   Func<string, bool> istLeer = String.IsNullOrEmpty;
namespace System
{
    // Liefert einen Wert vom Typ TResult, nimmt keine Argumente.
    public delegate TResult Func<TResult>();

    // Nimmt ein Argument vom Typ T, liefert TResult.
    public delegate TResult Func<T, TResult>(T arg);

    // Nimmt zwei Argumente (T1, T2), liefert TResult.
    public delegate TResult Func<T1, T2, TResult>(T1 arg1, T2 arg2);
}
