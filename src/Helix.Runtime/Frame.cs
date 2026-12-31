namespace Helix.Runtime;

/// <summary>
/// Ein Ausführungsframe: eine Methodeninstanz auf der Helix-Aufrufkette.
/// Enthält die lokalen Variablen (Parameter eingeschlossen, bei
/// Instanzmethoden ist Slot 0 = this), den Auswertungsstapel und den
/// Programmzähler.
/// </summary>
public sealed class Frame
{
    public RuntimeMethod Method { get; }

    /// <summary>Lokale Variablen: [this?] Parameter Locals.</summary>
    public object?[] Locals { get; }

    /// <summary>Der Auswertungsstapel (wächst bei Bedarf).</summary>
    public object?[] Stack;

    /// <summary>Aktuelle Stapeltiefe.</summary>
    public int Sp { get; set; }

    /// <summary>Programmzähler (Index in den Bytecode).</summary>
    public int Pc { get; set; }

    /// <summary>Startoffset der zuletzt dekodierten Instruktion (für Ausnahmesuche).</summary>
    public int LastInstrStart { get; set; }

    public Frame(RuntimeMethod method, object?[] argsIncludingThis)
    {
        Method = method;
        Locals = new object?[Math.Max(method.LocalCount, argsIncludingThis.Length)];
        Array.Copy(argsIncludingThis, Locals, argsIncludingThis.Length);
        Stack = new object?[Math.Max(method.MaxStack, 16)];
    }

    /// <summary>Legt einen Wert auf den Stapel (vergrößert ihn bei Bedarf).</summary>
    public void Push(object? value)
    {
        if (Sp >= Stack.Length)
        {
            Array.Resize(ref Stack, Math.Max(Stack.Length * 2, 16));
        }
        Stack[Sp++] = value;
    }

    /// <summary>Nimmt den obersten Wert vom Stapel.</summary>
    public object? Pop()
    {
        if (Sp <= 0)
        {
            throw new HelixRuntimeException(
                $"Stapel-Unterlauf in {Method.DeclaringType.FullName}::{Method.Name} (Pop bei leerem Stapel).");
        }
        return Stack[--Sp];
    }

    /// <summary>Nimmt n Werte vom Stapel (in ursprünglicher Reihenfolge).</summary>
    public object?[] PopArgs(int count)
    {
        if (Sp < count)
        {
            throw new HelixRuntimeException(
                $"Stapel-Unterlauf in {Method.DeclaringType.FullName}::{Method.Name} (brauche {count} Werte, habe {Sp}).");
        }
        var args = new object?[count];
        Sp -= count;
        Array.Copy(Stack, Sp, args, 0, count);
        return args;
    }
}
