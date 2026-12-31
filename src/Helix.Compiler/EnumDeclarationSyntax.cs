namespace Helix.Compiler;

/// <summary>Ein Member eines enums: Name plus optionaler expliziter Wert.</summary>
public sealed class EnumMemberSyntax : SyntaxNode
{
    public string Name { get; }
    public ExpressionSyntax? Value { get; }

    public EnumMemberSyntax(string name, ExpressionSyntax? value, SourceSpan span)
    {
        Name = name;
        Value = value;
        Span = span;
    }
}

/// <summary>
/// "enum Farbe { Rot, Gruen = 5, Blau }" – enums sind benannte int-Konstanten.
/// </summary>
public sealed class EnumDeclarationSyntax : SyntaxNode
{
    public string Name { get; set; } = "";
    public List<EnumMemberSyntax> Members { get; } = new();

    /// <summary>public enum (Standard: internal).</summary>
    public bool IsPublic { get; set; }

    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();

    public EnumDeclarationSyntax(SourceSpan span)
    {
        Span = span;
    }
}
