namespace Helix.Common;

/// <summary>
/// Definition einer Methode in einer .hxt-Typdatei: Signatur, Flags und –
/// wenn vorhanden – der Bytecode samt Debug-Informationen und Ausnahmetabelle.
/// </summary>
public sealed class MethodDefinition
{
    /// <summary>Name der Methode; Konstruktoren heißen ".ctor", statische Konstruktoren ".cctor".</summary>
    public string Name { get; set; } = "";

    /// <summary>Typverweis des Rückgabetyps ("void" bei keinem Rückgabewert).</summary>
    public string ReturnTypeRef { get; set; } = HelixTypeNames.Void;

    /// <summary>Typverweise der Parameter, in Deklarationsreihenfolge.</summary>
    public List<string> ParamTypeRefs { get; set; } = new();

    /// <summary>Modifier der Methode.</summary>
    public MemberFlags Flags { get; set; }

    /// <summary>Anzahl lokaler Variablen-Slots (Parameter eingeschlossen, this eingeschlossen).</summary>
    public int LocalCount { get; set; }

    /// <summary>Maximale Stapeltiefe (vom Emitter berechnet; die VM legt den Stapel einmalig an).</summary>
    public int MaxStack { get; set; }

    /// <summary>Der Bytecode; null bei abstract- oder extern-Methoden.</summary>
    public byte[]? Code { get; set; }

    /// <summary>try/catch-Tabelle (leer, wenn die Methode kein try/catch enthält).</summary>
    public List<ExceptionTableEntry> Exceptions { get; set; } = new();

    /// <summary>Zeilentabelle für den Debugger (Instruktions-Offset -> Quelltext-Zeile).</summary>
    public List<DebugLineEntry> Lines { get; set; } = new();

    /// <summary>Namen der lokalen Variablen für den Debugger.</summary>
    public List<LocalNameEntry> LocalNames { get; set; } = new();

    /// <summary>Quelldateien, auf die sich die Zeilentabelle bezieht (Relativpfade).</summary>
    public List<string> SourceFiles { get; set; } = new();
}
