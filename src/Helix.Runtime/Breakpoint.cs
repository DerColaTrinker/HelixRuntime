namespace Helix.Runtime;

/// <summary>
/// Ein Breakpoint des Debuggers: entweder Datei+Zeile oder eine Methode
/// (dann stoppt die VM vor der ersten Instruktion der Methode).
/// </summary>
public sealed class Breakpoint
{
    private static int _nextId = 1;

    public int Id { get; } = _nextId++;
    public string? File { get; }
    public int Line { get; }
    public string? MethodFullName { get; }
    public bool Enabled { get; set; } = true;

    public Breakpoint(string? file, int line, string? methodFullName)
    {
        File = file;
        Line = line;
        MethodFullName = methodFullName;
    }

    /// <summary>Passt der Breakpoint auf die angegebene Datei (exakt oder Pfadende)?</summary>
    public bool MatchesFile(string? file)
    {
        if (File is null || file is null) return false;
        return string.Equals(File, file, StringComparison.OrdinalIgnoreCase)
               || file.EndsWith(File, StringComparison.OrdinalIgnoreCase);
    }

    public string Format() => MethodFullName != null
        ? $"#{Id} Methode {MethodFullName}" + (Enabled ? "" : " (deaktiviert)")
        : $"#{Id} {File}:{Line}" + (Enabled ? "" : " (deaktiviert)");
}
