namespace Helix.Compiler;

/// <summary>
/// Der Bindungskontext beschreibt, "wo" der Binder sich gerade befindet:
/// welcher Typ, welche Methode, statisch oder instanz, welche Namespaces
/// und usings gelten. Wird beim Durchlaufen des Baums mitgeschleppt.
/// </summary>
public sealed class BindingContext
{
    /// <summary>Der Typ, dessen Member gerade gebunden werden.</summary>
    public TypeSymbol CurrentType { get; set; } = null!;

    /// <summary>Die Methode, deren Rumpf gerade gebunden wird.</summary>
    public MethodSymbol CurrentMethod { get; set; } = null!;

    /// <summary>Namespace-Kette, innerste zuerst (für Namensauflösung).</summary>
    public List<string> NamespaceChain { get; } = new();

    /// <summary>Usings der Datei, in der die Methode steht.</summary>
    public List<string> Usings { get; } = new();

    /// <summary>Lokale Variablen des aktuellen Gültigkeitsbereichs (flach pro Methode).</summary>
    public Dictionary<string, LocalSymbol> Locals { get; private set; } = new();

    /// <summary>Sichert den aktuellen lokalen Geltungsbereich (für Blöcke/Schleifen).</summary>
    public Dictionary<string, LocalSymbol> SnapshotLocals() => new(Locals);

    /// <summary>Stellt einen gesicherten Geltungsbereich wieder her.</summary>
    public void RestoreLocals(Dictionary<string, LocalSymbol> snapshot) => Locals = snapshot;

    /// <summary>
    /// Deklariert eine lokale Variable: in den Geltungsbereich aufnehmen UND
    /// sofort in die Debug-Liste der Methode schreiben (der Geltungsbereich
    /// verfällt am Blockende, der Slot und Name bleiben aber gültig).
    /// </summary>
    public void DeclareLocal(LocalSymbol symbol)
    {
        Locals[symbol.Name] = symbol;
        symbol.OwnerMethod ??= CurrentMethod;
        // Erfassbare Referenzen (Slot -1) haben keinen eigenen Slot — nicht
        // in die Debug-Namensliste aufnehmen.
        if (symbol.Slot >= 0)
        {
            CurrentMethod.LocalNameList.Add((symbol.Slot, symbol.Name));
        }
    }

    /// <summary>
    /// Im Lambda-Körper: das Display-Feld, das this des umgebenden Kontexts
    /// hält (Lambdas sind Instanz-Methoden auf der Display-Klasse).
    /// </summary>
    public FieldSymbol? ClosureThisField { get; set; }

    /// <summary>Im Lambda-Körper: die Display-Klasse der Methode.</summary>
    public TypeSymbol? ClosureType { get; set; }

    /// <summary>Verschachtelungstiefe von Schleifen (für break/continue).</summary>
    public int LoopDepth { get; set; }

    /// <summary>true im Rumpf einer Methode mit Iterator-Rückgabetyp
    /// (IEnumerable&lt;T&gt;/IEnumerator&lt;T&gt;) — dort ist yield erlaubt.
    /// Ein Iterator IM Sinne der VM ist die Methode erst, wenn tatsächlich
    /// yield vorkommt (HasYield).</summary>
    public bool InIterator { get; set; }

    /// <summary>true, wenn im Rumpf ein yield return/yield break gebunden wurde.</summary>
    public bool HasYield { get; set; }

    /// <summary>true, wenn im Iterator-Rumpf ein return MIT Wert gebunden wurde
    /// (HX2200 — wird im Nachlauf gemeldet, da yield auch nach return stehen kann).</summary>
    public bool IteratorReturnWithValue { get; set; }
    public SourceSpan IteratorReturnSpan { get; set; }

    /// <summary>Verschachtelungstiefe von switch-Blöcken (break verlässt auch diese).</summary>
    public int SwitchDepth { get; set; }

    /// <summary>Nächster freier Slot für lokale Variablen (wächst während des Bindens).</summary>
    public int NextSlot { get; set; }

    /// <summary>true im Körper eines erfassenden Lambdas.</summary>
    public bool InLambdaBody { get; set; }

    /// <summary>
    /// true, wenn ein impliziter this-Empfänger verfügbar ist — in Lambda-
    /// Körpern nur, wenn this erfasst wurde (das Display hält ihn in this0).
    /// </summary>
    public bool HasThis => !CurrentMethod.IsStatic && (!InLambdaBody || ClosureThisField != null);

    /// <summary>Kopie für Unterblöcke (z. B. for-Schleifen-Initialisierer).</summary>
    public BindingContext Clone()
    {
        var copy = (BindingContext)MemberwiseClone();
        copy.Locals = new Dictionary<string, LocalSymbol>(Locals);
        return copy;
    }
}
