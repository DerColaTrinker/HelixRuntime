namespace Helix.Compiler;

/// <summary>Ein Methodenparameter.</summary>
public sealed class ParameterSymbol : Symbol
{
    public override string Name { get; set; }
    public override string KindName => "Parameter";

    public TypeSymbol Type { get; }

    /// <summary>Slot in den lokalen Variablen der Methode (this ist Slot 0 bei Instanzmethoden).</summary>
    public int Slot { get; set; }

    /// <summary>Optionaler Parameter: Literal-Default (nur Literale in v1) oder null.</summary>
    public ExpressionSyntax? DefaultValue { get; set; }

    /// <summary>true bei out/ref-Parametern (der Typ ist intern OutRef&lt;T&gt;).</summary>
    public bool IsOutRef { get; set; }

    /// <summary>Das Value-Feld der OutRef&lt;T&gt;-Box (der Emitter leitet die
    /// Body-Zugriffe über dieses Feld).</summary>
    public FieldSymbol? OutRefValueField { get; set; }

    public ParameterSymbol(string name, TypeSymbol type)
    {
        Name = name;
        Type = type;
    }
}
