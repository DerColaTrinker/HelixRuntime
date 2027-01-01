// Das Ergebnis eines Iterator-Aufrufs ("yield return"): hält den
// Generator-Zustand (Methode + Argumente, Feld 0). GetEnumerator erzeugt
// pro Durchlauf einen frischen eingefrorenen Frame — mehrfache Iteration
// liefert wie in .NET unabhängige Durchläufe.
namespace System.Linq
{
    public class YieldSequence<T> : System.Collections.IEnumerable<T>
    {
        private int handle;

        public System.Collections.IEnumerator<T> GetEnumerator()
        {
            return new YieldEnumerator<T>(Generators.Start(this));
        }
    }
}
