namespace Helix.Compiler;

/// <summary>Ein Feld einer Klasse.</summary>
public sealed class FieldSymbol : Symbol
{
    /// <summary>///-Dokumentation des Feldes (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute des Feldes.</summary>
    public List<Helix.Common.AttributeEntry> Attributes { get; } = new();
    public override string Name { get; set; }
    public override string KindName => "Feld";

    /// <summary>Typ des Feldes.</summary>
    public TypeSymbol Type { get; }

    /// <summary>Modifier (Zugriff, static, readonly, const).</summary>
    public Helix.Common.MemberFlags Flags { get; set; }

    /// <summary>Bei const-Feldern: der zur Compilezeit bekannte Wert.</summary>
    public object? ConstValue { get; set; }

    /// <summary>Slot für Instanzfelder (im Feld-Array des Objekts); -1 bei statischen/const.</summary>
    public int Slot { get; set; } = -1;

    /// <summary>Slot für statische Felder (im statischen Speicher des Typs); -1 sonst.</summary>
    public int StaticSlot { get; set; } = -1;

    /// <summary>Die Klasse, die das Feld deklariert.</summary>
    public TypeSymbol Owner { get; }

    /// <summary>Synthetisches Feld (Backing-Field einer Auto-Property).</summary>
    public bool IsBackingField { get; set; }

    public FieldSymbol(string name, TypeSymbol type, Helix.Common.MemberFlags flags, TypeSymbol owner)
    {
        Name = name;
        Type = type;
        Flags = flags;
        Owner = owner;
    }

    public bool IsStatic => Flags.HasFlag(Helix.Common.MemberFlags.Static);
    public bool IsConst => Flags.HasFlag(Helix.Common.MemberFlags.Const);
    public bool IsReadOnly => Flags.HasFlag(Helix.Common.MemberFlags.ReadOnly);
}
