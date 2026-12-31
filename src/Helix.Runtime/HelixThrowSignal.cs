namespace Helix.Runtime;

/// <summary>Eine Position in der Aufrufkette (für Stack Traces).</summary>
public sealed class StackTraceEntry
{
    public RuntimeMethod Method { get; }
    public string? File { get; }
    public int Line { get; }

    public StackTraceEntry(RuntimeMethod method, string? file, int line)
    {
        Method = method;
        File = file;
        Line = line;
    }

    public string Format() => $"   bei {Method.DeclaringType.FullName}::{Method.Name}"
        + (File != null ? $" in {File}:{Line}" : "");
}

/// <summary>
/// Internes Signal der VM: Eine HCS-Ausnahme fliegt und sucht einen Handler.
/// Das Signal reist als .NET-Exception durch die verschachtelten
/// ExecuteMethod-Aufrufe; jeder Frame versucht zunächst, selbst zu fangen.
/// </summary>
public sealed class HelixThrowSignal : Exception
{
    /// <summary>Das HCS-Ausnahmeobjekt (Instanz einer Exception-Klasse).</summary>
    public HelixInstance Exception { get; }

    /// <summary>Der Frame, in dem die Ausnahme ausgelöst wurde.</summary>
    public Frame OriginFrame { get; }

    /// <summary>Offset der auslösenden Instruktion im Ursprungs-Frame.</summary>
    public int OriginOffset { get; }

    /// <summary>Aufrufkette zum Zeitpunkt des Auslösens (für Fehlermeldungen).</summary>
    public List<StackTraceEntry> Trace { get; }

    public HelixThrowSignal(HelixInstance exception, Frame originFrame, int originOffset, List<StackTraceEntry> trace)
        : base(exception.Type.FullName)
    {
        Exception = exception;
        OriginFrame = originFrame;
        OriginOffset = originOffset;
        Trace = trace;
    }
}

/// <summary>
/// Signal aus Intrinsics: Der Intrinsic will eine HCS-Ausnahme werfen
/// (z. B. int.Parse bei ungültiger Zahl). Der CallIntr-Handler im
/// Interpreter-Loop wandelt das in ein HelixThrowSignal um.
/// </summary>
public sealed class IntrinsicThrowSignal : Exception
{
    public HelixInstance Exception { get; }

    public IntrinsicThrowSignal(HelixInstance exception) => Exception = exception;
}

/// <summary>
/// Signal für System.Environment.Exit: beendet das Programm mit einem Code.
/// </summary>
public sealed class ProcessExitSignal : Exception
{
    public int Code { get; }

    public ProcessExitSignal(int code) => Code = code;
}

/// <summary>
/// Fehler der VM selbst (z. B. fehlender Typ im Archiv-Set) – nicht mit
/// HCS-Ausnahmen zu verwechseln.
/// </summary>
public sealed class HelixRuntimeException : Exception
{
    public HelixRuntimeException(string message) : base(message) { }
}
