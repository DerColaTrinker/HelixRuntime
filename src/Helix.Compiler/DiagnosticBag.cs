namespace Helix.Compiler;

/// <summary>
/// Eine Diagnose: eine Fehler- oder Warnmeldung mit Quelltextposition.
/// Jede Meldung hat eine Nummer (z. B. HX1001) und deutschen Text.
/// </summary>
public sealed class HelixDiagnostic
{
    public DiagnosticSeverity Severity { get; }
    public string Code { get; }
    public string Message { get; }
    public string File { get; }
    public int Line { get; }
    public int Column { get; }

    public HelixDiagnostic(DiagnosticSeverity severity, string code, string message, string file, int line, int column)
    {
        Severity = severity;
        Code = code;
        Message = message;
        File = file;
        Line = line;
        Column = column;
    }

    /// <summary>Formatierte Ein-Zeilen-Ausgabe, z. B. "src/Main.hx(12,5): Fehler HX1001: ...".</summary>
    public string Format()
    {
        string art = Severity == DiagnosticSeverity.Error ? "Fehler" : "Warnung";
        return $"{File}({Line},{Column}): {art} {Code}: {Message}";
    }
}

/// <summary>
/// Sammlung aller Diagnosen eines Kompilierungslaufs.
/// </summary>
public sealed class DiagnosticBag
{
    private readonly List<HelixDiagnostic> _items = new();

    /// <summary>Alle gesammelten Meldungen.</summary>
    public IReadOnlyList<HelixDiagnostic> Items => _items;

    /// <summary>Gibt es mindestens einen Fehler?</summary>
    public bool HasErrors => _items.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>Fügt eine Diagnose hinzu.</summary>
    public void Add(DiagnosticSeverity severity, string code, string message, SourceSpan span)
        => _items.Add(new HelixDiagnostic(severity, code, message, span.File, span.Line, span.Column));

    /// <summary>Sortiert nach Datei/Zeile ausgeben.</summary>
    public IEnumerable<string> FormatAll()
        => _items.OrderBy(d => d.File).ThenBy(d => d.Line).ThenBy(d => d.Column).Select(d => d.Format());
}
