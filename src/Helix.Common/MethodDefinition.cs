namespace Helix.Common;

/// <summary>
/// Definition einer Methode in einer .hxt-Typdatei: Signatur, Flags und –
/// wenn vorhanden – der Bytecode samt Debug-Informationen und Ausnahmetabelle.
/// </summary>
public sealed class MethodDefinition
{
    /// <summary>Name der Methode; Konstruktoren heißen ".ctor", statische Konstruktoren ".cctor".</summary>
    public string Name { get; set; } = "";

    /// <summary>///-Dokumentation der Methode (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute der Methode.</summary>
    public List<AttributeEntry> Attributes { get; set; } = new();

    /// <summary>Typverweis des Rückgabetyps ("void" bei keinem Rückgabewert).</summary>
    public string ReturnTypeRef { get; set; } = HelixTypeNames.Void;

    /// <summary>Typverweise der Parameter, in Deklarationsreihenfolge.</summary>
    public List<string> ParamTypeRefs { get; set; } = new();

    /// <summary>
    /// Typparameter einer generischen Methode ("T Max&lt;T&gt;(...)" -> ["T"]).
    /// Leer bei nicht-generischen Methoden. In den ParamTypeRefs stehen für
    /// Typparameter die Ersatzangabe "object" (die VM ist dynamisch getypt).
    /// </summary>
    public List<string> TypeParameters { get; set; } = new();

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

    /// <summary>
    /// Default-Werte optionaler Parameter (für Aufrufer aus anderen Archiven).
    /// Die Liste ist so lang wie die Parameter; Einträge mit Kind = None
    /// bedeuten "kein Default" (Pflichtparameter).
    /// </summary>
    public List<ParameterDefaultValue> ParamDefaults { get; set; } = new();
}

/// <summary>Ein serialisierter Default-Wert eines Parameters.</summary>
public sealed class ParameterDefaultValue
{
    public byte Kind { get; set; }   // 0=kein, 1=int, 2=double, 3=char, 4=string, 5=true, 6=false, 7=null
    public int IntValue { get; set; }
    public double DoubleValue { get; set; }
    public string StringValue { get; set; } = "";
}

