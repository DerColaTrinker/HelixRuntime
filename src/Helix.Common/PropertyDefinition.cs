namespace Helix.Common;

/// <summary>
/// Definition einer Property in einer .hxt-Typdatei.
/// Properties sind reine Compiler-Syntax: In der VM existieren nur die
/// Accessor-Methoden "get_Name" und "set_Name". Die Runtime braucht die
/// Property-Definition nur für Reflexion/Debugger.
/// </summary>
public sealed class PropertyDefinition
{
    /// <summary>Name der Property.</summary>
    public string Name { get; set; } = "";

    /// <summary>///-Dokumentation der Property (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute der Property.</summary>
    public List<AttributeEntry> Attributes { get; set; } = new();

    /// <summary>Typverweis des Property-Typs.</summary>
    public string TypeRef { get; set; } = "";

    /// <summary>Modifier der Property.</summary>
    public MemberFlags Flags { get; set; }

    /// <summary>Name der Getter-Methode ("get_X") oder "" wenn keine.</summary>
    public string GetterName { get; set; } = "";

    /// <summary>Name der Setter-Methode ("set_X") oder "" wenn keine.</summary>
    public string SetterName { get; set; } = "";
}
