using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Ein Typ im Typsystem des Compilers. Diese eine Klasse deckt drei Fälle ab:
///  1. Primitives (int, bool, string, object, void)
///  2. Arrays (Elementtyp + "[]")
///  3. Klassen (intern aus Quellcode oder extern aus einer .lib.hxa)
/// Das hält die Symbolwelt klein und gut verstehbar.
/// </summary>
public sealed class TypeSymbol : Symbol
{
    /// <summary>Voll qualifizierter Name ("Demo.Program", "int", "int[]").</summary>
    public string FullName { get; }

    /// <summary>Bei Primitives: welche Art; sonst None.</summary>
    public HelixPrimitiveKind Primitive { get; }

    /// <summary>Bei Arrays: der Elementtyp; sonst null.</summary>
    public TypeSymbol? ElementType { get; }

    /// <summary>Bei Klassen: die Basisklasse; null bei Wurzeltypen (System.Object).</summary>
    public TypeSymbol? BaseType { get; set; }

    /// <summary>Klassen-Flags (public, abstract, ...). Bei Primitives/Arrays None.</summary>
    public TypeFlags Flags { get; set; }

    /// <summary>Namespace der Klasse ("" = global).</summary>
    public string Namespace { get; set; } = "";

    /// <summary>true, wenn der Typ aus einer referenzierten Bibliothek kommt.</summary>
    public bool IsExternal { get; }

    /// <summary>Bei externen Typen: die geladene Definition aus dem Archiv.</summary>
    public Helix.Common.TypeDefinition? ExternalDefinition { get; }

    /// <summary>Bei internen Typen: der Syntaxknoten der Deklaration.</summary>
    public ClassDeclarationSyntax? Declaration { get; }

    // Member nur bei Klassen (intern oder extern):
    public List<FieldSymbol> Fields { get; } = new();
    public List<MethodSymbol> Methods { get; } = new();
    public List<PropertySymbol> Properties { get; } = new();

    private TypeSymbol(string fullName, HelixPrimitiveKind primitive, TypeSymbol? elementType,
        bool isExternal, Helix.Common.TypeDefinition? externalDefinition, ClassDeclarationSyntax? declaration)
    {
        FullName = fullName;
        Primitive = primitive;
        ElementType = elementType;
        IsExternal = isExternal;
        ExternalDefinition = externalDefinition;
        Declaration = declaration;
    }

    // ---- Fabrikmethoden -------------------------------------------------

    public static TypeSymbol CreatePrimitive(string name, HelixPrimitiveKind kind)
        => new(name, kind, null, false, null, null);

    public static TypeSymbol ArrayType(string fullName, TypeSymbol elementType)
        => new(fullName, HelixPrimitiveKind.None, elementType, false, null, null);

    public static TypeSymbol InternalClass(string fullName, string ns, ClassDeclarationSyntax declaration)
        => new(fullName, HelixPrimitiveKind.None, null, false, null, declaration) { Namespace = ns };

    public static TypeSymbol ExternalClass(Helix.Common.TypeDefinition definition)
        => new(definition.FullName, HelixPrimitiveKind.None, null, true, definition, null);

    // ---- Eigenschaften ---------------------------------------------------

    public bool IsPrimitive => Primitive != HelixPrimitiveKind.None;
    public bool IsArray => ElementType != null;
    public bool IsClass => !IsPrimitive && !IsArray;
    public bool IsStaticClass => Flags.HasFlag(TypeFlags.Static);
    public bool IsAbstractClass => Flags.HasFlag(TypeFlags.Abstract);
    public bool IsSealedClass => Flags.HasFlag(TypeFlags.Sealed);

    /// <summary>Anzahl Instanz-Feld-Slots inklusive aller Basisklassen (für Slot-Offsets).</summary>
    public int TotalInstanceFieldCount
        => (BaseType?.TotalInstanceFieldCount ?? 0) + Fields.Count(f => !f.IsStatic && !f.IsConst);

    public override string Name => FullName[(FullName.LastIndexOf('.') + 1)..];
    public override string KindName => IsArray ? "Arraytyp" : IsPrimitive ? "Primitiver Typ" : "Klasse";

    /// <summary>Prüft, ob dieser Typ von "other" erbt (inkl. Identität).</summary>
    public bool DerivesFrom(TypeSymbol? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        var current = BaseType;
        while (current != null)
        {
            if (ReferenceEquals(current, other)) return true;
            current = current.BaseType;
        }
        return false;
    }

    /// <summary>
    /// Alle Methoden dieses Namens – die am weitesten abgeleitete Deklaration
    /// gewinnt: Sobald ein Typ der Kette den Namen deklariert, wird nicht
    /// weiter nach oben gesucht (Verdecken ist in HCS verboten, daher eindeutig).
    /// </summary>
    public IEnumerable<MethodSymbol> GetMethodCandidates(string name)
    {
        for (TypeSymbol? t = this; t != null; t = t.BaseType)
        {
            bool found = false;
            foreach (var m in t.Methods)
            {
                if (m.Name == name)
                {
                    yield return m;
                    found = true;
                }
            }
            if (found) yield break;
        }
    }

    /// <summary>Findet ein Feld in der Vererbungskette.</summary>
    public FieldSymbol? FindField(string name)
    {
        for (TypeSymbol? t = this; t != null; t = t.BaseType)
        {
            foreach (var f in t.Fields)
            {
                if (f.Name == name) return f;
            }
        }
        return null;
    }

    /// <summary>Findet eine Property in der Vererbungskette.</summary>
    public PropertySymbol? FindProperty(string name)
    {
        for (TypeSymbol? t = this; t != null; t = t.BaseType)
        {
            foreach (var p in t.Properties)
            {
                if (p.Name == name) return p;
            }
        }
        return null;
    }

    public override string ToString() => FullName;
}
