// Generische Enumerator-Abstraktion: foreach funktioniert mit jedem Typ,
// der IEnumerable<T> implementiert (GetEnumerator -> MoveNext/Current).
// Der Namespace System.Collections hält die Interfaces zentral — die
// non-generischen Varianten gibt es nicht mehr — ArrayList wurde entfernt
// (List<T> ist der generische Nachfolger).
namespace System.Collections
{
    public interface IEnumerable<T>
    {
        IEnumerator<T> GetEnumerator();
    }

    public interface IEnumerator<T>
    {
        bool MoveNext();

        T Current { get; }
    }
}
