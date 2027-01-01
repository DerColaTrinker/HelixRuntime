namespace Helix.Compiler;

/// <summary>Eine lokale Variable im Methodenrumpf.</summary>
public sealed class LocalSymbol : Symbol
{
    /// <summary>
    /// Bei erfassten Variablen (Capturing-Lambdas): das Display-Feld, in dem
    /// die Variable jetzt lebt. null = normale lokale Variable (Slot).
    /// </summary>
    public FieldSymbol? CapturedField { get; set; }

    /// <summary>
    /// Bei out/ref-Parametern: das Value-Feld der OutRef&lt;T&gt;-Box. Der
    /// Emitter leitet Zugriffe auf die Variable über dieses Feld (LdLoc +
    /// LdFld/StFld) — die Box liegt im lokalen Slot.
    /// </summary>
    public FieldSymbol? OutRefField { get; set; }

    /// <summary>true bei der Lambda-seitigen Referenz auf eine erfasste Variable.</summary>
    public bool CapturedRef { get; set; }

    /// <summary>Vom Binder gesetzt: die Referenz wurde im Lambda-Körper benutzt.</summary>
    public bool CapturedUsed { get; set; }

    /// <summary>true bei lokalen Symbolen, die einen Methoden-Parameter spiegeln
    /// (deren Wert kommt vom Aufrufer in den Slot — Captures brauchen eine Kopie).</summary>
    public bool IsParameter { get; set; }

    /// <summary>
    /// Die Methode, in deren Kontext dieses Symbol deklariert wurde (Parameter-
    /// Kopien bei Captures gehen in ihren Prolog).
    /// </summary>
    public MethodSymbol? OwnerMethod { get; set; }

    /// <summary>
    /// Bei erfassbaren Referenzen (CapturedRef): das Symbol der umgebenden
    /// Ebene, aus dem die Referenz abgeleitet wurde (Kette bis zum Original).
    /// </summary>
    public LocalSymbol? CapturedOriginal { get; set; }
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
