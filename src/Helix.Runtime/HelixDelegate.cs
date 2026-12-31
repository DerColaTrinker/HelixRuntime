namespace Helix.Runtime;

/// <summary>
/// Ein Delegat: Methode + optionaler Empfänger ("Methode als Wert").
/// Wird vom Opcode NewDelegate erzeugt und von CallDelegate aufgerufen.
/// Für Instanzmethoden hält Target den Empfänger fest (Closure über this).
/// </summary>
public sealed class HelixDelegate : HelixObject
{
    /// <summary>Empfänger für Instanzmethoden; null bei statischen Methoden.</summary>
    public object? Target { get; }

    /// <summary>Die aufzurufende Methode (Signatur stammt aus dem Delegatentyp).</summary>
    public RuntimeMethod Method { get; }

    public HelixDelegate(object? target, RuntimeMethod method)
    {
        Target = target;
        Method = method;
    }

    public override string ToString() => "delegate: " + Method.Name;
}
