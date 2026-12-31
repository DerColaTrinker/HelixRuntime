namespace Helix.Common;

/// <summary>
/// Definition eines Feldes in einer .hxt-Typdatei.
/// </summary>
public sealed class FieldDefinition
{
    /// <summary>Name des Feldes.</summary>
    public string Name { get; set; } = "";

    /// <summary>///-Dokumentation des Feldes (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute des Feldes.</summary>
    public List<AttributeEntry> Attributes { get; set; } = new();

    /// <summary>Typverweis des Feldes.</summary>
    public string TypeRef { get; set; } = "";

    /// <summary>Modifier (public/private/..., static, readonly, const).</summary>
    public MemberFlags Flags { get; set; }

    /// <summary>
    /// Wert eines const-Feldes (int, bool oder string) – wird vom Compiler
    /// direkt in die Nutzungsstellen eingesetzt, steht hier nur zur Doku.
    /// null bei normalen Feldern.
    /// </summary>
    public object? Constant { get; set; }
}
