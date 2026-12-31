namespace Helix.Compiler;

/// <summary>Stärke einer Diagnose (Fehlermeldung des Compilers).</summary>
public enum DiagnosticSeverity
{
    /// <summary>Fehler – die Kompilierung schlägt fehl.</summary>
    Error,

    /// <summary>Warnung – die Kompilierung läuft weiter.</summary>
    Warning,
}
