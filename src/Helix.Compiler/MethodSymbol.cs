namespace Helix.Compiler;

/// <summary>Eine Methode (auch Konstruktoren und Property-Accessoren).</summary>
public sealed class MethodSymbol : Symbol
{
    public override string Name { get; set; }
    public override string KindName => "Methode";

    /// <summary>Rückgabetyp.</summary>
    public TypeSymbol ReturnType { get; }

    /// <summary>Parameter, in Deklarationsreihenfolge.</summary>
    public List<ParameterSymbol> Parameters { get; } = new();

    /// <summary>Modifier.</summary>
    public Helix.Common.MemberFlags Flags { get; set; }

    /// <summary>Die deklarierende Klasse.</summary>
    public TypeSymbol Owner { get; private set; }

    /// <summary>Der Rumpf (bei abstract/extern null).</summary>
    public BlockSyntax? Body { get; }

    /// <summary>Bei Konstruktoren: Argumente des expliziten ": base(...)"-Aufrufs.</summary>
    public List<ExpressionSyntax>? BaseArguments { get; set; }

    /// <summary>Lokale Variablen des Rumpfs (vom Binder erzeugt, Slots zugewiesen).</summary>
    public List<LocalSymbol> Locals { get; } = new();

    /// <summary>Instanz-Feld-Initialisierer (nur bei Konstruktoren; Literale).</summary>
    public List<(FieldSymbol Field, ExpressionSyntax Value)> InstanceInitializers { get; } = new();

    /// <summary>Statische Feld-Initialisierer (nur bei .cctor; Literale).</summary>
    public List<(FieldSymbol Field, ExpressionSyntax Value)> StaticInitializers { get; } = new();

    /// <summary>Anzahl lokaler Slots insgesamt (this + Parameter + Locals).</summary>
    public int TotalLocalSlots { get; set; }

    /// <summary>Namen + Slots aller Parameter/Lokalen (Debug-Info, vom Binder gefüllt).</summary>
    public List<(int Slot, string Name)> LocalNameList { get; } = new();

    /// <summary>Vom Binder aufgelöster Basisklassen-Konstruktor (bei Konstruktoren).</summary>
    public MethodSymbol? ResolvedBaseCtor { get; set; }

    /// <summary>"params int[] werte" – letzter Parameter sammelt Rest-Argumente.</summary>
    public bool IsParams { get; set; }

    /// <summary>true, wenn der Rumpf yield enthält (Iterator-Methode): Der
    /// Aufruf verpackt nur den Zustand; der Rumpf läuft im eingefrorenen
    /// Frame, fortgesetzt von MoveNext.</summary>
    public bool IsIterator { get; set; }

    /// <summary>
    /// Typparameter einer generischen Methode ("T Max&lt;T&gt;(...)" -> ["T"]).
    /// Leer bei nicht-generischen Methoden.
    /// </summary>
    public List<string> TypeParameters { get; } = new();

    /// <summary>true bei generischen Methoden (mit Typparametern).</summary>
    public bool IsGenericMethod => TypeParameters.Count > 0;

    /// <summary>///-Dokumentation der Methode (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>
    /// Bei Methoden mit erfassenden Lambdas: die Display-Klasse (__Closure_N),
    /// in der die erfassten Variablen leben. null = keine Captures.
    /// </summary>
    public TypeSymbol? ClosureType { get; set; }

    /// <summary>
    /// In Lambda-Methoden mit this-Capture: das Display-Feld, das den this des
    /// umgebenden Kontexts hält (der Emitter lädt this über dieses Feld).
    /// </summary>
    public FieldSymbol? ClosureThisField { get; set; }

    /// <summary>
    /// Erfasste Parameter: (Display-Feld, Quell-Slot). Der Emitter kopiert im
    /// Prolog der Methode die Slot-Werte in die Display-Felder.
    /// </summary>
    public List<(FieldSymbol Feld, int sourceSlot)> ClosureFieldCopies { get; } = new();

    /// <summary>Attribute der Methode ([Test], [Ignore("…")], …).</summary>
    public List<Helix.Common.AttributeEntry> Attributes { get; } = new();

    /// <summary>
    /// Bei instanzierten generischen Methoden (T durch konkrete Typen ersetzt):
    /// die ursprüngliche Definition. Der Emitter nutzt sie, um Methoden-
    /// Referenzen mit den Typparameter-Namen ("T") zu schreiben – so passen
    /// sie zur Definition im Archiv.
    /// </summary>
    public MethodSymbol? GenericDefinition { get; set; }

    public MethodSymbol(string name, TypeSymbol returnType, Helix.Common.MemberFlags flags, TypeSymbol owner, BlockSyntax? body)
    {
        Name = name;
        ReturnType = returnType;
        Flags = flags;
        Owner = owner;
        Body = body;
    }

    public bool IsStatic => Flags.HasFlag(Helix.Common.MemberFlags.Static);
    public bool IsVirtual => Flags.HasFlag(Helix.Common.MemberFlags.Virtual);
    public bool IsAbstract => Flags.HasFlag(Helix.Common.MemberFlags.Abstract);
    public bool IsOverride => Flags.HasFlag(Helix.Common.MemberFlags.Override);
    public bool IsExtern => Flags.HasFlag(Helix.Common.MemberFlags.Extern);
    public bool IsPublic => Flags.HasFlag(Helix.Common.MemberFlags.Public);

    /// <summary>Konstruktor? (Name-Konvention der Runtime)</summary>
    public bool IsConstructor => Name == ".ctor";

    /// <summary>Statischer Konstruktor? (Name-Konvention der Runtime)</summary>
    public bool IsStaticConstructor => Name == ".cctor";

    /// <summary>Typverweise der Parameter als Stringliste (fürs Archivformat).</summary>
    public List<string> ParamTypeRefs => Parameters.Select(p => p.Type.FullName).ToList();

    public override string ToString() => $"{Owner.FullName}::{Name}";
}
