using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// "helix doc" – erzeugt Markdown-Dokumentation aus einem Archiv. Die
/// ///-Kommentare liegen bereits in der .hxa (FormatVersion 4) — dieser
/// Befehl liest NUR Metadaten (keine VM, kein Ausführen):
///
///   helix doc bin/App.hxa               → docs/ im aktuellen Ordner
///   helix doc bin/App.hxa --out docs/   → derselbe Ordner explizit
///
/// Pro Typ eine Datei (im Namespaces-Ordner, z. B. docs/Demo/Punkt.md)
/// plus index.md: Der Index listet pro Namespace alle Typen mit Art und
/// Kurzbeschreibung (verlinkt); jede Typ-Datei enthält Signatur, Doku,
/// Attribute und öffentliche Member. Compiler-Generiertes (Backing-
/// Fields, Lambda-Methoden, Mock-Klassen) wird ausgelassen.
/// </summary>
public static class DocCommand
{
    public static int Run(CliArguments args)
    {
        string? path = args.Positional.Count > 0 ? args.Positional[0] : null;
        if (path == null || !File.Exists(path))
        {
            Console.Error.WriteLine("Verwendung: helix doc <archiv> [--out <ordner>]");
            return 2;
        }

        // Ausgabe-Ordner: --out oder "docs" im aktuellen Ordner.
        string outputDir = args.Option("out") ?? "docs";

        using var reader = new ArchiveReader(path);

        // Typen nach Namespace gruppieren (Präfix vor dem letzten Punkt).
        var groups = new SortedDictionary<string, List<TypeDefinition>>(StringComparer.Ordinal);
        foreach (string typeName in reader.TypeNames)
        {
            if (IsGenerated(typeName)) continue;
            var def = reader.TryReadType(typeName);
            if (def is null) continue;
            string ns = def.FullName.Contains('.')
                ? def.FullName[..def.FullName.LastIndexOf('.')]
                : "";
            if (!groups.TryGetValue(ns, out var list))
            {
                list = new List<TypeDefinition>();
                groups[ns] = list;
            }
            list.Add(def);
        }

        if (groups.Count == 0)
        {
            Console.Error.WriteLine("Fehler: Das Archiv enthält keine dokumentierbaren Typen.");
            return 1;
        }

        // Pro Typ eine Datei im Namespaces-Ordner ("Demo.Punkt" →
        // <out>/Demo/Punkt.md; Typen ohne Namespace direkt in <out>/).
        Directory.CreateDirectory(outputDir);
        int typeCount = 0;
        foreach (var group in groups)
        {
            foreach (var def in group.Value.OrderBy(d => d.FullName, StringComparer.Ordinal))
            {
                string name = def.FullName[(def.FullName.LastIndexOf('.') + 1)..];
                string namespacePath = group.Key.Length == 0 ? "" : group.Key.Replace('.', '/');
                string filePath = Path.Combine(outputDir,
                    (namespacePath.Length == 0 ? name + ".md" : namespacePath + "/" + name + ".md").Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                File.WriteAllText(filePath, TypeMarkdown(def, group.Key));
                typeCount++;
            }
        }

        File.WriteAllText(Path.Combine(outputDir, "index.md"), IndexMarkdown(reader, groups));
        Console.WriteLine($"Dokumentation erzeugt: {outputDir}/ (index.md, {typeCount} Typen)");
        return 0;
    }

    /// <summary>Compiler-generierte Typen/Member nicht dokumentieren.</summary>
    private static bool IsGenerated(string name)
        => name.Contains("__Mock_") || name.Contains("__Delegate_")
           || name.Contains("__Closure_") || name.Contains("<Lambda>")
           || name.EndsWith("__TestRunner");

    /// <summary>Die Index-Datei: Titel, Version, pro Namespace eine Tabelle.</summary>
    private static string IndexMarkdown(ArchiveReader reader, SortedDictionary<string, List<TypeDefinition>> groups)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# " + reader.Manifest.Name);
        if (!string.IsNullOrEmpty(reader.Manifest.Version))
        {
            sb.AppendLine("Version " + reader.Manifest.Version);
        }
        int typeCount = groups.Sum(g => g.Value.Count);
        sb.AppendLine();
        sb.AppendLine(typeCount + " Typen in " + groups.Count + (groups.Count == 1 ? " Namespace:" : " Namespaces:"));
        sb.AppendLine();

        foreach (var group in groups)
        {
            sb.AppendLine("## " + (group.Key.Length == 0 ? "(global)" : group.Key));
            sb.AppendLine();
            sb.AppendLine("| Typ | Art | Beschreibung |");
            sb.AppendLine("| --- | --- | --- |");
            foreach (var def in group.Value.OrderBy(d => d.FullName, StringComparer.Ordinal))
            {
                string name = def.FullName[(def.FullName.LastIndexOf('.') + 1)..];
                string link = group.Key.Length == 0 ? name + ".md"
                    : group.Key.Replace('.', '/') + "/" + name + ".md";
                string description = firstLine(def.Doc).Replace("|", "\\|");
                sb.AppendLine("| [" + name + "](" + link + ") | " + TypeArt(def) + " | " + description + " |");
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    /// <summary>
    /// Eine Typ-Datei: Zurück-Link, Überschrift, Namespace, dann die
    /// Member-Details (Modifier, Basis, Doku, Attribute, Felder, ...).
    /// </summary>
    private static string TypeMarkdown(TypeDefinition def, string ns)
    {
        var sb = new System.Text.StringBuilder();

        // Zurück zum Index — so viele Ebenen hoch wie der Namespace tief ist.
        int depth = ns.Length == 0 ? 0 : ns.Split('.').Length;
        string backLink = depth == 0 ? "[← Index](index.md)"
            : "[← Index](" + string.Join("/", Enumerable.Repeat("..", depth)) + "/index.md)";
        sb.AppendLine(backLink);
        sb.AppendLine();

        string name = def.FullName[(def.FullName.LastIndexOf('.') + 1)..];
        sb.AppendLine("# " + TypeArt(def) + " " + name);
        sb.AppendLine();
        sb.AppendLine("*Namespace: " + (ns.Length == 0 ? "(global)" : ns) + "*");
        sb.AppendLine();

        DocumentMembers(sb, def);
        return sb.ToString();
    }

    /// <summary>Art eines Typs als Text ("class", "struct", "enum", ...).</summary>
    private static string TypeArt(TypeDefinition def)
        => def.Flags.HasFlag(TypeFlags.Interface) ? "interface"
           : def.Flags.HasFlag(TypeFlags.Enum) ? "enum"
           : def.Flags.HasFlag(TypeFlags.Delegate) ? "delegate"
           : def.Flags.HasFlag(TypeFlags.Struct) ? "struct"
           : "class";

    /// <summary>Modifier, Basisklasse, Doku, Attribute und öffentliche Member.</summary>
    private static void DocumentMembers(System.Text.StringBuilder sb, TypeDefinition def)
    {
        // Modifier-Zeile
        var modifier = new List<string>();
        if (def.Flags.HasFlag(TypeFlags.Public)) modifier.Add("public");
        if (def.Flags.HasFlag(TypeFlags.Abstract)) modifier.Add("abstract");
        if (def.Flags.HasFlag(TypeFlags.Sealed)) modifier.Add("sealed");
        if (def.Flags.HasFlag(TypeFlags.Static)) modifier.Add("static");
        if (def.Flags.HasFlag(TypeFlags.Test)) modifier.Add("test");
        if (modifier.Count > 0) sb.AppendLine("*" + string.Join(" ", modifier) + "*");
        if (def.BaseTypeRef.Length > 0 && def.BaseTypeRef != "System.Object")
        {
            sb.AppendLine("*basiert auf* `" + def.BaseTypeRef + "`");
        }
        sb.AppendLine();

        // Doku (///-Text, mehrere Zeilen erhalten; <summary>-Tags werden
        // beim Rendern entfernt — beide Quell-Stile erzeugen sauberes Markdown)
        if (def.Doc.Length > 0)
        {
            foreach (string line in def.Doc.Split('\n')) sb.AppendLine(CleanDoc(line.Trim()));
            sb.AppendLine();
        }

        // Attribute
        if (def.Attributes.Count > 0)
        {
            sb.AppendLine("Attribute: " + AttributeText(def.Attributes));
            sb.AppendLine();
        }

        // Enum-Werte (const-Felder mit Konstante)
        if (def.Flags.HasFlag(TypeFlags.Enum))
        {
            foreach (var field in def.Fields)
            {
                string value = field.Constant?.ToString() ?? "?";
                sb.AppendLine("- `" + field.Name + "` = " + value + (field.Doc.Length > 0 ? " — " + firstLine(field.Doc) : ""));
            }
            sb.AppendLine();
            return;
        }

        // Öffentliche Felder
        var fields = def.Fields.Where(f => f.Flags.HasFlag(MemberFlags.Public) && !f.Name.Contains("k__BackingField")).ToList();
        if (fields.Count > 0)
        {
            sb.AppendLine("**Felder**");
            sb.AppendLine();
            foreach (var field in fields)
            {
                string staticPrefix = field.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
                sb.AppendLine("- `" + staticPrefix + field.TypeRef + " " + field.Name + "`"
                    + (field.Doc.Length > 0 ? " — " + firstLine(field.Doc) : ""));
            }
            sb.AppendLine();
        }

        // Öffentliche Properties
        var props = def.Properties.Where(p => p.Flags.HasFlag(MemberFlags.Public)).ToList();
        if (props.Count > 0)
        {
            sb.AppendLine("**Properties**");
            sb.AppendLine();
            foreach (var prop in props)
            {
                string accessors = "";
                if (prop.GetterName.Length > 0 && prop.SetterName.Length > 0) accessors = "{ get; set; }";
                else if (prop.GetterName.Length > 0) accessors = "{ get; }";
                else if (prop.SetterName.Length > 0) accessors = "{ set; }";
                string staticPrefix = prop.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
                sb.AppendLine("- `" + staticPrefix + prop.TypeRef + " " + prop.Name + " " + accessors + "`"
                    + (prop.Doc.Length > 0 ? " — " + firstLine(prop.Doc) : ""));
            }
            sb.AppendLine();
        }

        // Öffentliche Methoden (ohne Accessoren/Operatoren-Noise)
        var methods = def.Methods.Where(m => m.Flags.HasFlag(MemberFlags.Public)
            && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_")
            && !m.Name.StartsWith("op_")
            && !m.Name.StartsWith("<Lambda>")).ToList();
        if (methods.Count > 0)
        {
            sb.AppendLine("**Methoden**");
            sb.AppendLine();
            foreach (var m in methods)
            {
                sb.AppendLine("- `" + methodSignature(m) + "`"
                    + (m.Doc.Length > 0 ? " — " + firstLine(m.Doc) : ""));
            }
            sb.AppendLine();
        }
    }

    /// <summary>Signatur einer Methode als Text ("int Add(int a, int b)").</summary>
    private static string methodSignature(MethodDefinition m)
    {
        string name = m.Name == ".ctor" ? "new" : m.Name;
        string staticPrefix = m.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
        var parameter = string.Join(", ", m.ParamTypeRefs.Select((p, i) => p + " arg" + (i + 1)));
        string returnType = m.ReturnTypeRef == "void" ? "void" : m.ReturnTypeRef;
        if (m.Name == ".ctor") returnType = "";
        return staticPrefix + returnType + (returnType.Length > 0 ? " " : "") + name + "(" + parameter + ")";
    }

    /// <summary>Attribute als Text: [Name] bzw. [Name("wert")].</summary>
    private static string AttributeText(IReadOnlyList<AttributeEntry> attribute)
    {
        var parts = new List<string>();
        foreach (var a in attribute)
        {
            string value = a.ValueAsText();
            parts.Add(value.Length > 0 ? "[" + a.Name + "(\"" + value + "\")]" : "[" + a.Name + "]");
        }
        return string.Join(" ", parts);
    }

    /// <summary>Erste Zeile eines Doku-Texts (für Listen-Kommentare).</summary>
    private static string firstLine(string doc)
    {
        int newline = doc.IndexOf('\n');
        return CleanDoc(newline < 0 ? doc.Trim() : doc[..newline].Trim());
    }

    /// <summary>Entfernt &lt;summary&gt;-Markup aus ///-Texten.</summary>
    private static string CleanDoc(string text)
    {
        return text.Replace("<summary>", "").Replace("</summary>", "").Trim();
    }
}
