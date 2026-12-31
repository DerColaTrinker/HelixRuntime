namespace Helix.Compiler;

/// <summary>
/// Ein Konstruktor. Ohne expliziten ": base(...)"-Aufruf erzeugt der Emitter
/// automatisch den Aufruf des parameterlosen Basiskonstruktors.
/// </summary>
public sealed class ConstructorDeclarationSyntax : MemberDeclarationSyntax
{
    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();
    /// <summary>Name der Klasse (wird auf Übereinstimmung geprüft).</summary>
    public string Name { get; }

    /// <summary>Parameter.</summary>
    public List<ParameterSyntax> Parameters { get; } = new();

    /// <summary>Argumente des ": base(...)"-Aufrufs; null wenn keiner angegeben.</summary>
    public List<ExpressionSyntax>? BaseArguments { get; set; }

    /// <summary>Konstrukturrumpf.</summary>
    public BlockSyntax Body { get; set; }

    public ConstructorDeclarationSyntax(string name, BlockSyntax body, SourceSpan span)
    {
        Name = name;
        Body = body;
        Span = span;
    }
}
