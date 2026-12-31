namespace Helix.Common;

/// <summary>
/// Eine Feld-Referenz: Auf welches Feld eines (ggf. fremden) Typs verweist
/// eine Instruktion wie LdFld/StFld/LdSFld/StSFld?
/// </summary>
public sealed class FieldRefEntry
{
    /// <summary>Index des Typverweises, an dem das Feld deklariert ist.</summary>
    public int TypeRefIndex { get; set; }

    /// <summary>Name des Feldes.</summary>
    public string Name { get; set; } = "";
}
