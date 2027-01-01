namespace Helix.Compiler;

/// <summary>
/// Eine Typangabe im Quelltext, z. B. "int", "System.Console", "Greeter[]".
/// Der Parser speichert nur den geschriebenen Namen; der Binder löst ihn auf.
/// </summary>
public sealed class TypeSyntax : SyntaxNode
{
    /// <summary>Der geschriebene Name (punktierte Bezeichnerkette oder Schlüsselwort).</summary>
    public string Name { get; }

    /// <summary>true, wenn "[]" angehängt wurde (1-dimensionales Array).</summary>
    public bool IsArray { get; set; }

    /// <summary>true, wenn "?" angehängt wurde (Null-Zulässigkeit für Referenz-Typen).</summary>
    public bool IsNullable { get; set; }

    /// <summary>Ist der Name ein Primitive-Schlüsselwort?</summary>
    public bool IsPrimitive => Name is "int" or "double" or "char" or "bool" or "string" or "object" or "void";

    /// <summary>Typargumente bei generischen Typen ("List<int>" -> [int]).</summary>
    public List<TypeSyntax> GenericArguments { get; } = new();

    public TypeSyntax(string name, bool isArray, SourceSpan span)
    {
        Name = name;
        IsArray = isArray;
        Span = span;
    }

    /// <summary>Der vollständige geschriebene Name inkl. Typargumenten und Array-Suffix.</summary>
    public string WrittenName
    {
        get
        {
            string name = Name;
            if (GenericArguments.Count > 0)
            {
                name += "<" + string.Join(", ", GenericArguments.Select(a => a.WrittenName)) + ">";
            }
            if (IsArray) name += "[]";
            return name;
        }
    }
}
