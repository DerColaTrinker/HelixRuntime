namespace Helix.Common;

/// <summary>
/// Ein Eintrag in der Zeilentabelle (Debug-Information): An welcher
/// Quelltext-Position steht die Instruktion an Offset IlOffset?
/// Der Debugger nutzt das für Breakpoints, Schrittmodus und Backtrace.
/// </summary>
public sealed class DebugLineEntry
{
    /// <summary>Byte-Offset der Instruktion im Methoden-Bytecode.</summary>
    public int IlOffset { get; set; }

    /// <summary>Index in die Quelltext-Dateiliste der Typdatei.</summary>
    public int SourceFileIndex { get; set; }

    /// <summary>Zeilennummer (1-basiert) in der Quelldatei.</summary>
    public int Line { get; set; }
}
