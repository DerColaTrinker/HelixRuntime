using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// "helix doc" – erzeugt Markdown-Dokumentation aus einem Archiv. Die
/// ///-Kommentare liegen bereits in der .hxa (FormatVersion 4) — dieser
/// Befehl liest NUR Metadaten (keine VM, kein Ausführen):
///
///   helix doc bin/App.hxa               → App.md im aktuellen Ordner
///   helix doc bin/App.hxa --out docs/   → docs/App.md
///
/// Pro Typ: Signatur, Doku, Attribute, öffentliche Member. Compiler-
/// Generiertes (Backing-Fields, Lambda-Methoden, Mock-Klassen) wird
/// ausgelassen.
/// </summary>
public static class DocCommand
{
    public static int Run(CliArguments args)
    {
        string? pfad = args.Positional.Count > 0 ? args.Positional[0] : null;
        if (pfad == null || !File.Exists(pfad))
        {
            Console.Error.WriteLine("Verwendung: helix doc <archiv> [--out <datei.md>]");
            return 2;
        }

        // Ausgabe-Datei: --out oder <archivname>.md im aktuellen Ordner.
        string ausgabe = args.Option("out")
            ?? Path.ChangeExtension(Path.GetFileName(pfad), ".md");

        var fehler = new List<string>();
        using var reader = new ArchiveReader(pfad);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# " + reader.Manifest.Name);
        if (!string.IsNullOrEmpty(reader.Manifest.Version))
        {
            sb.AppendLine("Version " + reader.Manifest.Version);
        }
        sb.AppendLine();

        // Typen nach Namespace gruppieren (Präfix vor dem letzten Punkt).
        var gruppen = new SortedDictionary<string, List<TypeDefinition>>(StringComparer.Ordinal);
        foreach (string typeName in reader.TypeNames)
        {
            if (IstGeneriert(typeName)) continue;
            var def = reader.TryReadType(typeName);
            if (def is null) continue;
            string ns = def.FullName.Contains('.')
                ? def.FullName[..def.FullName.LastIndexOf('.')]
                : "";
            if (!gruppen.TryGetValue(ns, out var liste))
            {
                liste = new List<TypeDefinition>();
                gruppen[ns] = liste;
            }
            liste.Add(def);
        }

        if (gruppen.Count == 0)
        {
            Console.Error.WriteLine("Fehler: Das Archiv enthält keine dokumentierbaren Typen.");
            return 1;
        }

        foreach (var gruppe in gruppen)
        {
            sb.AppendLine("## " + (gruppe.Key.Length == 0 ? "(global)" : gruppe.Key));
            sb.AppendLine();
            foreach (var def in gruppe.Value.OrderBy(d => d.FullName, StringComparer.Ordinal))
            {
                DokumentiereTyp(sb, def);
            }
        }

        File.WriteAllText(ausgabe, sb.ToString());
        Console.WriteLine($"Dokumentation erzeugt: {ausgabe} ({gruppen.Sum(g => g.Value.Count)} Typen)");
        return 0;
    }

    /// <summary>Compiler-generierte Typen/Member nicht dokumentieren.</summary>
    private static bool IstGeneriert(string name)
        => name.Contains("__Mock_") || name.Contains("__Delegate_")
           || name.Contains("__Closure_") || name.Contains("<Lambda>")
           || name.EndsWith("__TestRunner");

    private static void DokumentiereTyp(System.Text.StringBuilder sb, TypeDefinition def)
    {
        string art = def.Flags.HasFlag(TypeFlags.Interface) ? "interface"
            : def.Flags.HasFlag(TypeFlags.Enum) ? "enum"
            : def.Flags.HasFlag(TypeFlags.Delegate) ? "delegate"
            : def.Flags.HasFlag(TypeFlags.Struct) ? "struct"
            : "class";

        string name = def.FullName[(def.FullName.LastIndexOf('.') + 1)..];
        sb.AppendLine("### " + art + " " + name);
        sb.AppendLine();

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

        // Doku (///-Text, mehrere Zeilen erhalten)
        if (def.Doc.Length > 0)
        {
            foreach (string zeile in def.Doc.Split('\n')) sb.AppendLine(zeile.Trim());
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
            foreach (var feld in def.Fields)
            {
                string wert = feld.Constant?.ToString() ?? "?";
                sb.AppendLine("- `" + feld.Name + "` = " + wert + (feld.Doc.Length > 0 ? " — " + ErsteZeile(feld.Doc) : ""));
            }
            sb.AppendLine();
            return;
        }

        // Öffentliche Felder
        var felder = def.Fields.Where(f => f.Flags.HasFlag(MemberFlags.Public) && !f.Name.Contains("k__BackingField")).ToList();
        if (felder.Count > 0)
        {
            sb.AppendLine("**Felder**");
            sb.AppendLine();
            foreach (var feld in felder)
            {
                string statisch = feld.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
                sb.AppendLine("- `" + statisch + feld.TypeRef + " " + feld.Name + "`"
                    + (feld.Doc.Length > 0 ? " — " + ErsteZeile(feld.Doc) : ""));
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
                string zugriff = "";
                if (prop.GetterName.Length > 0 && prop.SetterName.Length > 0) zugriff = "{ get; set; }";
                else if (prop.GetterName.Length > 0) zugriff = "{ get; }";
                else if (prop.SetterName.Length > 0) zugriff = "{ set; }";
                string statisch = prop.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
                sb.AppendLine("- `" + statisch + prop.TypeRef + " " + prop.Name + " " + zugriff + "`"
                    + (prop.Doc.Length > 0 ? " — " + ErsteZeile(prop.Doc) : ""));
            }
            sb.AppendLine();
        }

        // Öffentliche Methoden (ohne Accessoren/Operatoren-Noise)
        var methoden = def.Methods.Where(m => m.Flags.HasFlag(MemberFlags.Public)
            && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_")
            && !m.Name.StartsWith("<Lambda>")).ToList();
        if (methoden.Count > 0)
        {
            sb.AppendLine("**Methoden**");
            sb.AppendLine();
            foreach (var m in methoden)
            {
                sb.AppendLine("- `" + MethodenSignatur(m) + "`"
                    + (m.Doc.Length > 0 ? " — " + ErsteZeile(m.Doc) : ""));
            }
            sb.AppendLine();
        }
    }

    /// <summary>Signatur einer Methode als Text ("int Add(int a, int b)").</summary>
    private static string MethodenSignatur(MethodDefinition m)
    {
        string name = m.Name == ".ctor" ? "new" : m.Name;
        string statisch = m.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
        var parameter = string.Join(", ", m.ParamTypeRefs.Select((p, i) => p + " arg" + (i + 1)));
        string rückgabe = m.ReturnTypeRef == "void" ? "void" : m.ReturnTypeRef;
        if (m.Name == ".ctor") rückgabe = "";
        return statisch + rückgabe + (rückgabe.Length > 0 ? " " : "") + name + "(" + parameter + ")";
    }

    /// <summary>Attribute als Text: [Name] bzw. [Name("wert")].</summary>
    private static string AttributeText(IReadOnlyList<AttributeEntry> attribute)
    {
        var teile = new List<string>();
        foreach (var a in attribute)
        {
            string wert = a.ValueAsText();
            teile.Add(wert.Length > 0 ? "[" + a.Name + "(\"" + wert + "\")]" : "[" + a.Name + "]");
        }
        return string.Join(" ", teile);
    }

    /// <summary>Erste Zeile eines Doku-Texts (für Listen-Kommentare).</summary>
    private static string ErsteZeile(string doc)
    {
        int umbruch = doc.IndexOf('\n');
        return umbruch < 0 ? doc.Trim() : doc[..umbruch].Trim();
    }
}
