namespace Helix.Compiler;

/// <summary>
/// Eine Property. In der VM existieren nur die Accessor-Methoden
/// ("get_Name"/"set_Name", Indexer: "get_Item"/"set_Item").
/// </summary>
public sealed class PropertySymbol : Symbol
{
    /// <summary>///-Dokumentation der Property (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute der Property.</summary>
    public List<Helix.Common.AttributeEntry> Attributes { get; } = new();
    public override string Name { get; set; }
    public override string KindName => "Property";

    public TypeSymbol Type { get; }

    public Helix.Common.MemberFlags Flags { get; set; }

    /// <summary>Die deklarierende Klasse.</summary>
    public TypeSymbol Owner { get; }

    /// <summary>Getter-Methode oder null.</summary>
    public MethodSymbol? Getter { get; set; }

    /// <summary>Setter-Methode oder null.</summary>
    public MethodSymbol? Setter { get; set; }

    /// <summary>Backing-Field bei Auto-Properties.</summary>
    public FieldSymbol? BackingField { get; set; }

    /// <summary>true bei Indexern ("this[int i]").</summary>
    public bool IsIndexer { get; }

    /// <summary>Parametertyp eines Indexers.</summary>
    public TypeSymbol? IndexType { get; set; }

    public PropertySymbol(string name, TypeSymbol type, Helix.Common.MemberFlags flags, TypeSymbol owner,
        bool isIndexer = false, TypeSymbol? indexType = null)
    {
        Name = name;
        Type = type;
        Flags = flags;
        Owner = owner;
        IsIndexer = isIndexer;
        IndexType = indexType;
    }

    /// <summary>Name der Getter-Methode in der Runtime.</summary>
    public string GetterName => IsIndexer ? "get_Item" : "get_" + Name;

    /// <summary>Name der Setter-Methode in der Runtime.</summary>
    public string SetterName => IsIndexer ? "set_Item" : "set_" + Name;
}
