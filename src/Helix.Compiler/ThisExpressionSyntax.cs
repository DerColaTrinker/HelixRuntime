namespace Helix.Compiler;

/// <summary>"this" – Referenz auf die aktuelle Instanz.</summary>
public sealed class ThisExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// In Lambdas mit this-Capture: das Display-Feld, das den this des
    /// umgebenden Kontexts hält (Zugriff über die Display-Instanz).
    /// </summary>
    public FieldSymbol? BoundCapturedField { get; set; }
}
