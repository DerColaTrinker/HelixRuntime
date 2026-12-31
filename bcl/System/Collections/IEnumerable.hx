// Enumerator-Abstraktion: foreach funktioniert mit jedem Typ, der
// IEnumerable implementiert (GetEnumerator -> MoveNext/Current).
namespace System.Collections
{
    public interface IEnumerable
    {
        IEnumerator GetEnumerator();
    }

    public interface IEnumerator
    {
        bool MoveNext();

        object Current { get; }
    }
}
