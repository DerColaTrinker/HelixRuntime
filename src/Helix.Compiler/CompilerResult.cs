namespace Helix.Compiler;

/// <summary>Ergebnis eines Kompilierungslaufs.</summary>
public sealed class CompilerResult
{
    /// <summary>true, wenn das Archiv erfolgreich erzeugt wurde.</summary>
    public bool Success { get; init; }

    /// <summary>Alle gesammelten Diagnosen (Fehler und Warnungen).</summary>
    public DiagnosticBag Diagnostics { get; init; } = new();

    /// <summary>Pfad der erzeugten Datei (bei Erfolg).</summary>
    public string? OutputPath { get; init; }

    /// <summary>Anzahl der kompilierten Klassen.</summary>
    public int TypeCount { get; init; }

    /// <summary>Die geladenen Quelltexte (für Fehlermeldungen mit Quellauszug).</summary>
    public IReadOnlyList<SourceText> SourceTexts { get; init; } = Array.Empty<SourceText>();
}
