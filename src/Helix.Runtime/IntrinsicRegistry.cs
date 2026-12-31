namespace Helix.Runtime;

/// <summary>
/// Signatur eines Intrinsics: bekommt die VM und die gepoppten Argumente,
/// liefert das Ergebnis (oder <see cref="IntrinsicRegistry.VoidResult"/> bei void).
/// </summary>
public delegate object? IntrinsicMethod(VirtualMachine vm, object?[] args);

/// <summary>
/// Registry der nativen Funktionen der Runtime (Intrinsics). Externe
/// HCS-Methoden ("extern") werden über den Namen "Typ::Methode" hierauf
/// abgebildet – so erreicht die Basisklassenbibliothek die Fähigkeiten der
/// Runtime (Konsole, String-Operationen, GC, ...).
/// </summary>
public sealed class IntrinsicRegistry
{
    /// <summary>Sentinel für Intrinsics ohne Rückgabewert.</summary>
    public static readonly object VoidResult = new();

    private readonly Dictionary<string, (int Arity, IntrinsicMethod Method)> _entries = new();

    /// <summary>Registriert einen Intrinsic mit seiner Argumentanzahl.</summary>
    public void Register(string name, int arity, IntrinsicMethod method)
        => _entries[name] = (arity, method);

    public bool TryGet(string name, out int arity, out IntrinsicMethod method)
    {
        if (_entries.TryGetValue(name, out var entry))
        {
            arity = entry.Arity;
            method = entry.Method;
            return true;
        }
        arity = 0;
        method = null!;
        return false;
    }
}
