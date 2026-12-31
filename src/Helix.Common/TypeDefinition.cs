namespace Helix.Common;

/// <summary>
/// Die vollständige Definition eines Typs, so wie sie in einer .hxt-Datei
/// innerhalb eines Archivs liegt. Der Emitter erzeugt sie, die Runtime liest
/// sie und baut daraus ihre Laufzeit-Repräsentation.
/// </summary>
public sealed class TypeDefinition
{
    /// <summary>Voll qualifizierter Name, z. B. "System.Object" oder "Demo.Program".</summary>
    public string FullName { get; set; } = "";

    /// <summary>///-Dokumentation der Klasse (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute der Klasse ([Test], [Ignore("…")], …).</summary>
    public List<AttributeEntry> Attributes { get; set; } = new();

    /// <summary>Klassen-Flags (public, abstract, sealed, static).</summary>
    public TypeFlags Flags { get; set; }

    /// <summary>Typverweis der Basisklasse; "" für System.Object-artige Wurzeltypen.</summary>
    public string BaseTypeRef { get; set; } = "";

    /// <summary>Typverweise der implementierten Interfaces.</summary>
    public List<string> InterfaceRefs { get; set; } = new();

    /// <summary>Alle Felder (instanz + statisch), in Deklarationsreihenfolge.</summary>
    public List<FieldDefinition> Fields { get; set; } = new();

    /// <summary>Alle Methoden (inkl. Konstruktoren, Accessoren), in Deklarationsreihenfolge.</summary>
    public List<MethodDefinition> Methods { get; set; } = new();

    /// <summary>Alle Properties (für Reflexion und Debugger).</summary>
    public List<PropertyDefinition> Properties { get; set; } = new();

    /// <summary>Tabelle der Typverweise (dedupliziert); Opcodes verweisen per Index darauf.</summary>
    public List<string> TypeRefs { get; set; } = new();

    /// <summary>Tabelle der String-Literale (dedupliziert); LdcStr verweist per Index darauf.</summary>
    public List<string> Strings { get; set; } = new();

    /// <summary>Tabelle der Methoden-Referenzen; Call/CallVirt/NewObj verweisen per Index darauf.</summary>
    public List<MethodRefEntry> MethodRefs { get; set; } = new();

    /// <summary>Tabelle der Feld-Referenzen; LdFld/StFld/... verweisen per Index darauf.</summary>
    public List<FieldRefEntry> FieldRefs { get; set; } = new();

    /// <summary>Sucht die Methode mit Name + passenden Parametertypen (exakt).</summary>
    public MethodDefinition? FindMethod(string name, IList<string> paramTypeRefs)
    {
        foreach (var m in Methods)
        {
            if (m.Name != name || m.ParamTypeRefs.Count != paramTypeRefs.Count) continue;
            bool equal = true;
            for (int i = 0; i < paramTypeRefs.Count; i++)
            {
                if (m.ParamTypeRefs[i] != paramTypeRefs[i]) { equal = false; break; }
            }
            if (equal) return m;
        }
        return null;
    }
}
