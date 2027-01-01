namespace Helix.Cli;

/// <summary>
/// Simpler Befehlszeilen-Parser für die helix-CLI (ohne externe Pakete).
///
/// Unterstützt:
///   - Positionsargumente: helix build MeinProjekt
///   - Schalter mit Wert:  --ref pfad.lib.hxa
///   - boolesche Schalter: --lib
///   - Trenner "--":       all danach sind Programmargumente (für run)
/// </summary>
public sealed class CliArguments
{
    /// <summary>Das Kommando (erstes Argument), z. B. "build".</summary>
    public string? Command { get; set; }

    /// <summary>Positionsargumente nach dem Kommando (vor "--").</summary>
    public List<string> Positional { get; } = new();

    /// <summary>Optionen mit Wert: Name -> Liste der Werte (--ref mehrfach möglich).</summary>
    public Dictionary<string, List<string>> Options { get; } = new();

    /// <summary>Alles nach "--" (Programmargumente).</summary>
    public List<string> AfterDoubleDash { get; } = new();

    /// <summary>Ist der boolesche Schalter gesetzt?</summary>
    public bool HasFlag(string name) => Options.ContainsKey(name);

    /// <summary>Erster Wert einer Option oder null.</summary>
    public string? Option(string name)
        => Options.TryGetValue(name, out var values) && values.Count > 0 ? values[0] : null;

    /// <summary>Alle Werte einer Option (leer, wenn nicht angegeben).</summary>
    public IReadOnlyList<string> OptionList(string name)
        => Options.TryGetValue(name, out var values) ? values : (IReadOnlyList<string>)Array.Empty<string>();

    /// <summary>Optionen, die einen Wert erwarten (auch getrennt: "--out datei").</summary>
    private static readonly HashSet<string> ValueFlags = new(StringComparer.Ordinal)
    {
        "ref", "bcl", "out", "name", "project", "filter",
    };

    /// <summary>Parst die Befehlszeile.</summary>
    public static CliArguments Parse(string[] args)
    {
        var result = new CliArguments();
        bool afterDoubleDash = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            if (afterDoubleDash)
            {
                result.AfterDoubleDash.Add(arg);
                continue;
            }
            if (arg == "--")
            {
                afterDoubleDash = true;
                continue;
            }
            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                string name = arg[2..];
                // "name=wert" wird ebenfalls akzeptiert.
                int eq = name.IndexOf('=');
                if (eq >= 0)
                {
                    AddOption(result, name[..eq], name[(eq + 1)..]);
                }
                else if (ValueFlags.Contains(name) && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    // Getrennte Schreibweise: "--out datei"
                    AddOption(result, name, args[i + 1]);
                    i++;
                }
                else
                {
                    AddOption(result, name, "");
                }
                continue;
            }
            if (result.Command is null)
            {
                result.Command = arg;
            }
            else
            {
                result.Positional.Add(arg);
            }
        }
        return result;
    }

    private static void AddOption(CliArguments result, string name, string value)
    {
        if (!result.Options.TryGetValue(name, out var list))
        {
            list = new List<string>();
            result.Options[name] = list;
        }
        if (value.Length > 0) list.Add(value);
    }
}
