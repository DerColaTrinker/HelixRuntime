namespace Helix.Runtime;

/// <summary>Ergebnis einer Programmausführung.</summary>
public sealed class ExecutionResult
{
    /// <summary>Rückgabewert von Main (bzw. Exit-Code).</summary>
    public int ExitCode { get; init; }

    /// <summary>true, wenn eine unbehandelte HCS-Ausnahme das Programm beendet hat.</summary>
    public bool UncaughtException { get; init; }

    /// <summary>Kurzbeschreibung der unbehandelten Ausnahme (falls vorhanden).</summary>
    public string? ExceptionSummary { get; init; }
}
