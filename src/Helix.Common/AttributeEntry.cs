namespace Helix.Common;

/// <summary>
/// Ein serialisiertes Attribut: Name plus optionales Literal-Argument.
/// Zahlen/bools werden typisiert gespeichert; Reflection liefert den Wert
/// als Text ("42", "true", "…").
/// </summary>
public sealed class AttributeEntry
{
    /// <summary>Name des Attributs (z. B. "Test", "Ignore").</summary>
    public string Name { get; set; } = "";

    /// <summary>Art des Arguments: 0=keins, 1=int, 2=double, 3=char, 4=string, 5=true, 6=false.</summary>
    public byte Kind { get; set; }

    public long IntValue { get; set; }
    public double DoubleValue { get; set; }
    public char CharValue { get; set; }
    public string StringValue { get; set; } = "";

    /// <summary>Der Wert als Text (für Reflection und Fehlermeldungen).</summary>
    public string ValueAsText() => Kind switch
    {
        1 => IntValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
        2 => DoubleValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
        3 => CharValue.ToString(),
        4 => StringValue,
        5 => "true",
        6 => "false",
        _ => "",
    };
}
