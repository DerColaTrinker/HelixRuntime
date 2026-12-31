// Generische Enumerator-Abstraktion: foreach funktioniert mit jedem Typ,
// der IEnumerable<T> implementiert (GetEnumerator -> MoveNext/Current).
// Gegenstück zur non-generischen Variante in System.Collections.
namespace System.Collections.Generic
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
