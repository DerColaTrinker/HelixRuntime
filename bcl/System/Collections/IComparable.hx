// Comparier-Interface: Typen, die sich selbst mit Artgenossen vergleichen
// können (List<T>.Sort ohne Comparer nutzt es zur Laufzeit, sobald der
// Laufzeit-Interface-Dispatch verfügbar ist; bis dahin Sort(compare)).
namespace System.Collections
{
    public interface IComparable<T>
    {
        int CompareTo(T other);
    }
}
