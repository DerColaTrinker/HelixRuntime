namespace Helix.Compiler;

/// <summary>Ein Methodenparameter.</summary>
public sealed class ParameterSymbol : Symbol
{
    public override string Name { get; }
    public override string KindName => "Parameter";

    public TypeSymbol Type { get; }

    /// <summary>Slot in den lokalen Variablen der Methode (this ist Slot 0 bei Instanzmethoden).</summary>
    public int Slot { get; set; }

    public ParameterSymbol(string name, TypeSymbol type)
    {
        Name = name;
        Type = type;
    }
}
