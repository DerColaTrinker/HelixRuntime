namespace Helix.Compiler;

/// <summary>
/// Eine geladene Quelldatei: Pfad (wie im Archiv referenziert), Inhalt und
/// ein Zeilenindex für schnelle Zeilennummern-Berechnung.
/// </summary>
public sealed class SourceText
{
    /// <summary>Pfad, wie er im Build übergeben wurde (z. B. "src/Main.hx").</summary>
    public string Path { get; }

    /// <summary>Der vollständige Inhalt der Datei.</summary>
    public string Text { get; }

    /// <summary>Offsets der Zeilenanfänge (Zeile 1 beginnt bei 0).</summary>
    private readonly int[] _lineStarts;

    public SourceText(string path, string text)
    {
        Path = path;
        Text = text;
        var starts = new List<int> { 0 };
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n') starts.Add(i + 1);
        }
        _lineStarts = starts.ToArray();
    }

    /// <summary>Anzahl der Zeilen.</summary>
    public int LineCount => _lineStarts.Length;

    /// <summary>Berechnet Zeile/Spalte (1-basiert) für einen Offset.</summary>
    public (int Line, int Column) GetLineColumn(int offset)
    {
        // Binärsuche über die Zeilenanfänge.
        int lo = 0, hi = _lineStarts.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (_lineStarts[mid] <= offset) lo = mid; else hi = mid - 1;
        }
        return (lo + 1, offset - _lineStarts[lo] + 1);
    }

    /// <summary>Liefert den Text einer Zeile (1-basiert, ohne Zeilenumbruch).</summary>
    public string GetLineText(int line)
    {
        if (line < 1 || line > _lineStarts.Length) return "";
        int start = _lineStarts[line - 1];
        int end = line < _lineStarts.Length ? _lineStarts[line] : Text.Length;
        return Text[start..end].TrimEnd('\r', '\n');
    }
}
