namespace Helix.Compiler;

/// <summary>
/// Ein Attribut in eckigen Klammern vor einer Deklaration:
///   [Test]  [Ignore("noch nicht fertig")]  [Timeout(5000)]
/// Der Name ist freiwählbar; ein optionales Argument muss ein Literal sein
/// (int, long, double, char, string, true/false). Attribute werden 1:1 in
/// das Archiv serialisiert und sind über Reflection lesbar.
/// </summary>
public sealed class AttributeSyntax : SyntaxNode
{
    /// <summary>Name des Attributs (ohne Klammern), z. B. "Test".</summary>
    public string Name { get; }

    /// <summary>Optionales Literal-Argument; null wenn keins angegeben wurde.</summary>
    public ExpressionSyntax? Value { get; set; }

    public AttributeSyntax(string name, SourceSpan span)
    {
        Name = name;
        Span = span;
    }
}
