namespace Helix.Compiler;

/// <summary>Eine lokale Variable im Methodenrumpf.</summary>
public sealed class LocalSymbol : Symbol
{
    public override string Name { get; set; }
    public override string KindName => "lokale Variable";

    public TypeSymbol Type { get; }

    /// <summary>Slot in den lokalen Variablen der Methode.</summary>
    public int Slot { get; set; }

    public LocalSymbol(string name, TypeSymbol type, int slot)
    {
        Name = name;
        Type = type;
        Slot = slot;
    }
}
