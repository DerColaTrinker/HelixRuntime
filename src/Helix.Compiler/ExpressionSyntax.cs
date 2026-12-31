namespace Helix.Compiler;

/// <summary>Basisklasse aller Ausdrücke.</summary>
public abstract class ExpressionSyntax : SyntaxNode
{
    /// <summary>
    /// Der statische Typ des Ausdrucks – vom Binder gesetzt.
    /// (Der Binder annotiert den AST, statt einen separaten "Bound Tree"
    /// zu bauen. Das hält den Compiler klein und gut lesbar.)
    /// </summary>
    public TypeSymbol? BoundType { get; set; }

    /// <summary>
    /// Vom Binder gefundenes Ziel des Ausdrucks – z. B. die lokale Variable
    /// bei einem Bezeichner, das Feld bei Member-Zugriff, die Methode bei
    /// einem Aufruf. Genauer Typ: siehe jeweilige Node-Klasse.
    /// </summary>
    public Symbol? BoundSymbol { get; set; }
}
