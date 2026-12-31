namespace Helix.Compiler;

/// <summary>
/// Eine Position im Quelltext (Datei, Zeile, Spalte) – für Diagnosen und
/// Debug-Informationen.
/// </summary>
public sealed class SourceSpan
{
    public string File { get; }
    public int Line { get; }
    public int Column { get; }

    public static readonly SourceSpan None = new("", 0, 0);

    public SourceSpan(string file, int line, int column)
    {
        File = file;
        Line = line;
        Column = column;
    }
}
