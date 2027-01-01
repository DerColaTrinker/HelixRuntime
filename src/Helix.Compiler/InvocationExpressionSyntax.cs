namespace Helix.Compiler;

/// <summary>Methodenaufruf: "Empfänger.Name(args)" oder "Name(args)" (statisch).</summary>
public sealed class InvocationExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// Bei Erweiterungsaufrufen: Der Empfänger wurde bereits als Argument 0
    /// eingefügt (schützt vor Doppel-Insert bei erneuter Bindung).
    /// </summary>
    public bool ExtensionReceiverInserted { get; set; }

    /// <summary>Empfänger: Bezeichner, Member-Zugriff, this/base-Zugriff.</summary>
    public ExpressionSyntax Receiver { get; }

    /// <summary>Argumente.</summary>
    public List<ExpressionSyntax> Arguments { get; } = new();

    /// <summary>
    /// Explizite Typargumente ("Max<int>(1, 2)" -> [int]). Vom Binder
    /// ausgewertet, um die Typparameter der Methode zu ersetzen.
    /// </summary>
    public List<TypeSyntax> TypeArguments { get; } = new();

    /// <summary>
    /// Vom Binder gesetzt: true, wenn der Aufruf über "base." erfolgt
    /// (dann nicht-virtuell, d. h. die Basisklassen-Implementierung).
    /// </summary>
    public bool BoundIsBaseCall { get; set; }

    /// <summary>
    /// Vom Binder gesetzt: true bei unqualifizierten Instanz-Aufrufen
    /// ("Methode()" statt "this.Methode()") – der Empfänger ist this.
    /// </summary>
    public bool BoundImplicitThisCall { get; set; }

    public InvocationExpressionSyntax(ExpressionSyntax receiver, SourceSpan span)
    {
        Receiver = receiver;
        Span = span;
    }
}
