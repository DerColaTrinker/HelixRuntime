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

    /// <summary>Entfernt Diagnosen ab einem Index (für Parser-Backtracking).</summary>
    public void RemoveFrom(int index) => _items.RemoveRange(index, _items.Count - index);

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

    /// <summary>
    /// Formatiert alle Diagnosen mit Quellauszug und Caret-Zeile:
    ///   src/Main.hx(12,5): Fehler HX2051: 'break' ist nur ...
    ///
    ///      int x = break;
    ///              ^^^^^
    /// </summary>
    public IEnumerable<string> FormatAllWithSource(IReadOnlyList<SourceText> sources)
    {
        var quelleNachPfad = new Dictionary<string, SourceText>();
        foreach (var source in sources)
        {
            quelleNachPfad[source.Path] = source;
        }

        foreach (var diag in _items.OrderBy(d => d.File).ThenBy(d => d.Line).ThenBy(d => d.Column))
        {
            yield return diag.Format();

            if (!quelleNachPfad.TryGetValue(diag.File, out var source)) continue;
            if (diag.Line < 1 || diag.Line > source.LineCount) continue;

            string zeilenText = source.GetLineText(diag.Line);
            if (string.IsNullOrWhiteSpace(zeilenText)) continue;

            // Die Quellzeile mit 4 Leerzeichen Einzug.
            yield return "";
            yield return "    " + zeilenText;

            // Caret-Zeile: ^ unter dem Fehlerbereich.
            int spalte = Math.Max(0, diag.Column - 1);
            int laenge = Math.Max(1, Math.Min(zeilenText.Length - spalte, diag.Message.Length > 20 ? 10 : diag.Message.Length));
            // Die Länge schätzen: so viele Zeichen wie sinnvoll markieren.
            laenge = Math.Max(1, Math.Min(laenge, zeilenText.Length - spalte));
            string caret = new string(' ', 4 + spalte) + new string('^', laenge);
            yield return caret;
            yield return "";
        }
    }
}
