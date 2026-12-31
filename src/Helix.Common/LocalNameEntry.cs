namespace Helix.Common;

/// <summary>
/// Zuordnung Slot -> Name einer lokalen Variable (Debug-Information).
/// Damit kann der Debugger "locals" anzeigen und "p name" auswerten.
/// </summary>
public sealed class LocalNameEntry
{
    /// <summary>Slot-Index der lokalen Variable (bzw. Parameters).</summary>
    public int Slot { get; set; }

    /// <summary>Name, wie er im Quellcode steht.</summary>
    public string Name { get; set; } = "";
}
