namespace Helix.Compiler;

/// <summary>
/// Ein out/ref-Argument: "out x" (bestehende Variable) oder
/// "out int x" / "out var x" (Inline-Deklaration). Der Binder erstellt
/// eine temporäre OutRef&lt;T&gt;-Box und kopiert nach dem Aufruf den Wert
/// in die Ziel-Variable.
/// </summary>
public sealed class OutArgumentSyntax : ExpressionSyntax
{
    /// <summary>true bei "ref" (in dieser Version semantisch wie out).</summary>
    public bool IsRef { get; }

    /// <summary>Der deklarierte Typ (null bei bestehender Variable).</summary>
    public TypeSyntax? Type { get; }

    /// <summary>Der Ziel-Variablen-Name (null bei bestehender Variable).</summary>
    public string? Name { get; }

    /// <summary>Bei bestehender Variable: der Ausdruck (Identifier).</summary>
    public ExpressionSyntax? Value { get; set; }

    /// <summary>Vom Binder gesetzt: die temporäre OutRef&lt;T&gt;-Local.</summary>
    public LocalSymbol? BoundTempSymbol { get; set; }

    /// <summary>Vom Binder gesetzt: die Ziel-Variable (bestehend oder inline deklariert).</summary>
    public LocalSymbol? BoundTargetSymbol { get; set; }

    /// <summary>Vom Binder gesetzt: das Value-Feld der OutRef&lt;T&gt;-Box (der Emitter liest die Feld-Referenz).</summary>
    public FieldSymbol? BoundValueField { get; set; }

    public OutArgumentSyntax(bool isRef, TypeSyntax? type, string? name, SourceSpan span)
    {
        IsRef = isRef;
        Type = type;
        Name = name;
        Span = span;
    }
}
