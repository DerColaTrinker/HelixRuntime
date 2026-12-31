namespace Helix.Compiler;

/// <summary>
/// Eine Property-Deklaration:
///   public string Name { get { return ...; } }
///   public int Count { get; set; }            (Auto-Property)
///   public object this[int index] { get { ... } set { ... } }   (Indexer)
/// </summary>
public sealed class PropertyDeclarationSyntax : MemberDeclarationSyntax
{
    /// <summary>Property-Typ.</summary>
    public TypeSyntax Type { get; }

    /// <summary>Property-Name; bei einem Indexer "this".</summary>
    public string Name { get; set; }

    /// <summary>Parameter eines Indexers; leer bei normalen Properties.</summary>
    public List<ParameterSyntax> IndexParameters { get; } = new();

    /// <summary>Die Accessoren (get/set), genau einer pro Art.</summary>
    public List<AccessorDeclarationSyntax> Accessors { get; } = new();

    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();

    public PropertyDeclarationSyntax(
        TypeSyntax type, string name, SourceSpan span)
    {
        Type = type;
        Name = name;
        Span = span;
    }
}
