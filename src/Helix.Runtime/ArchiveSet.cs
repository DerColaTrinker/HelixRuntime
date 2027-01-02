using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Das Archiv-Set: alle Archive, über die die VM Typen auflöst
/// (Anwendung + externe Bibliotheken + eingebettete Bibliotheken + BCL).
/// Typen werden lazy geladen: Erst wenn ein Typname erstmals gebraucht wird,
/// wird seine .hxt-Datei gelesen und in eine RuntimeType übersetzt.
/// </summary>
public sealed class ArchiveSet : IDisposable
{
    private readonly List<ArchiveReader> _archives = new();
    private readonly Dictionary<string, RuntimeType> _types = new(StringComparer.Ordinal);
    // Generische Definitionen (Basisname -> Definition) für Laufzeit-Instanziierung.
    private readonly Dictionary<string, TypeDefinition> _genericDefinitions = new(StringComparer.Ordinal);

    /// <summary>Fehler aus dem Aufbau (z. B. doppelte Typnamen).</summary>
    public List<string> Errors { get; } = new();

    /// <summary>Alle Archive in Auflösungsreihenfolge (frühere gewinnen bei Namenskonflikten).</summary>
    public IReadOnlyList<ArchiveReader> Archives => _archives;

    /// <summary>
    /// Baut ein Archiv-Set. Doppelte Typnamen über verschiedene Archive
    /// hinweg sind ein Fehler (klare Meldung statt stiller Erstgewinn).
    /// </summary>
    public static ArchiveSet Create(IEnumerable<ArchiveReader> archives)
    {
        var set = new ArchiveSet();
        var typeNameOwners = new Dictionary<string, string>();

        foreach (var archive in archives)
        {
            set._archives.Add(archive);
            // Bytecode-Verifikation beim Laden: Strukturfehler (manipulierte/
            // korrupte Archive) laufen nicht in die VM.
            set.Errors.AddRange(archive.VerifyAll());
            foreach (string typeName in archive.TypeNames)
            {
                // Generische Definitionen ("Demo.List<T>") für die Laufzeit-
                // Instanziierung unter dem Basisnamen registrieren.
                int lt = typeName.IndexOf('<');
                if (lt > 0)
                {
                    set._genericDefinitions[typeName[..lt]] = null!; // Platzhalter; die Definition wird lazy geladen
                }
                if (typeNameOwners.TryGetValue(typeName, out string? firstOwner))
                {
                    set.Errors.Add(
                        $"Typkonflikt: '{typeName}' ist sowohl in '{firstOwner}' als auch in '{archive.DisplayName}' enthalten.");
                }
                else
                {
                    typeNameOwners[typeName] = archive.DisplayName;
                }
            }
        }
        return set;
    }

    /// <summary>Liefert einen Typ (lazy geladen); null, wenn er in keinem Archiv liegt.</summary>
    public RuntimeType? FindType(string fullName)
    {
        if (_types.TryGetValue(fullName, out var cached)) return cached;

        // Generische Instanz: "System.Collections.List<int>" -> Definition
        // "System.Collections.List<T>" laden und Typ-Refs substituieren.
        int lt = fullName.IndexOf('<');
        if (lt > 0)
        {
            return ResolveRuntimeGeneric(fullName);
        }

        foreach (var archive in _archives)
        {
            var definition = archive.TryReadType(fullName);
            if (definition is null) continue;

            var type = BuildType(definition);
            _types[fullName] = type;

            // Generische Definitionen für spätere Instanziierung merken.
            if (definition.FullName.Contains('<'))
            {
                string baseName = definition.FullName[..definition.FullName.IndexOf('<')];
                _genericDefinitions[baseName] = definition;
            }

            return type;
        }
        return null;
    }

    /// <summary>
    /// Instanziiert eine generische Definition zur Laufzeit: Die Typ-Refs der
    /// Definition ("T", "T[]") werden durch die Argument-Namen ("int", "int[]")
    /// ersetzt – ein reiner String-Austausch in der Typ-Refs-Tabelle, alle
    /// Methoden-/Feld-Referenzen (Indizes) bleiben gültig.
    /// </summary>
    private RuntimeType? ResolveRuntimeGeneric(string fullName)
    {
        // Bereits instanziiert?
        // (Der _types-Cache wird am Ende gefüllt.)

        int lt = fullName.IndexOf('<');
        string baseName = fullName[..lt];
        string argsText = fullName[(lt + 1)..^1];

        // Definition in allen Archiven suchen: Der Platzhalter im
        // _genericDefinitions-Cache sagt uns, dass es eine Definition gibt;
        // wir suchen den .hxt-Eintrag über die Archiv-Typnamen.
        TypeDefinition? definition = null;
        foreach (var archive in _archives)
        {
            foreach (string typeName in archive.TypeNames)
            {
                int defLt2 = typeName.IndexOf('<');
                if (defLt2 <= 0) continue;
                if (typeName[..defLt2] != baseName) continue;
                definition = archive.TryReadType(typeName);
                if (definition != null) break;
            }
            if (definition != null) break;
        }
        if (definition == null) return null;

        // Generische Definition im Cache merken.
        string defBase = definition.FullName[..definition.FullName.IndexOf('<')];
        _genericDefinitions[defBase] = definition;

        // Argumente auflösen (String-Liste, rekursiv für verschachtelte Generics).
        var argStrings = SplitGenericArgs(argsText);
        // Typparameter-Namen aus dem Definitions-Namen lesen.
        int defLt = definition.FullName.IndexOf('<');
        string paramText = definition.FullName[(defLt + 1)..^1];
        var paramNames = SplitGenericArgs(paramText).Select(p => p.Trim()).ToList();
        if (argStrings.Count != paramNames.Count) return null;

        // Substitutions-Map: "T" -> "int", "K" -> "string" etc.
        var map = new Dictionary<string, string>();
        for (int i = 0; i < paramNames.Count; i++)
        {
            map[paramNames[i]] = argStrings[i].Trim();
        }

        // Kopie der Definition mit substituierten Strings erzeugen.
        var instanceDef = new TypeDefinition
        {
            FullName = fullName,
            Flags = definition.Flags & ~TypeFlags.Enum,
            BaseTypeRef = SubstituteStringRef(definition.BaseTypeRef, map),
        };
        foreach (string iface in definition.InterfaceRefs)
        {
            instanceDef.InterfaceRefs.Add(SubstituteStringRef(iface, map));
        }
        foreach (var field in definition.Fields)
        {
            instanceDef.Fields.Add(new FieldDefinition
            {
                Name = field.Name,
                TypeRef = SubstituteStringRef(field.TypeRef, map),
                Flags = field.Flags,
                Constant = field.Constant,
            });
        }
        foreach (var method in definition.Methods)
        {
            instanceDef.Methods.Add(new MethodDefinition
            {
                Name = method.Name,
                ReturnTypeRef = SubstituteStringRef(method.ReturnTypeRef, map),
                ParamTypeRefs = method.ParamTypeRefs.Select(p => SubstituteStringRef(p, map)).ToList(),
                Flags = method.Flags,
                LocalCount = method.LocalCount,
                MaxStack = method.MaxStack,
                Code = method.Code,
                Exceptions = method.Exceptions,
                Lines = method.Lines,
                LocalNames = method.LocalNames,
                SourceFiles = method.SourceFiles,
                ParamDefaults = method.ParamDefaults,
            });
        }
        foreach (var prop in definition.Properties)
        {
            instanceDef.Properties.Add(new PropertyDefinition
            {
                Name = prop.Name,
                TypeRef = SubstituteStringRef(prop.TypeRef, map),
                Flags = prop.Flags,
                GetterName = prop.GetterName,
                SetterName = prop.SetterName,
            });
        }

        // Typ-Refs substituieren (die Indizes in den Ref-Tabellen bleiben gültig).
        instanceDef.TypeRefs = definition.TypeRefs
            .Select(r => SubstituteStringRef(r, map))
            .ToList();
        instanceDef.Strings = definition.Strings;

        // MethodRefs/FeldRefs: TypeRef-Indizes bleiben, aber die Tabelle
        // dahinter wurde substituiert ✓.
        instanceDef.MethodRefs = definition.MethodRefs;
        instanceDef.FieldRefs = definition.FieldRefs;

        var type = BuildType(instanceDef);
        _types[fullName] = type;
        return type;
    }

    /// <summary>Ersetzt Typparameter-Namen in einem Typ-Verweis-String.</summary>
    private static string SubstituteStringRef(string typeRef, Dictionary<string, string> map)
    {
        if (map.TryGetValue(typeRef, out var direct)) return direct;
        if (typeRef.EndsWith("[]"))
        {
            string elem = typeRef[..^2];
            if (map.TryGetValue(elem, out var elemArg)) return elemArg + "[]";
        }
        // Generische Verschachtelung: "List<T>" -> "List<int>".
        int lt = typeRef.IndexOf('<');
        if (lt > 0 && typeRef.EndsWith(">"))
        {
            string baseType = typeRef[..lt];
            string inner = typeRef[(lt + 1)..^1];
            var innerArgs = SplitGenericArgs(inner).Select(a => SubstituteStringRef(a.Trim(), map)).ToList();
            return baseType + "<" + string.Join(", ", innerArgs) + ">";
        }
        return typeRef;
    }

    internal static List<string> SplitGenericArgs(string text)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '<') depth++;
            else if (text[i] == '>') depth--;
            else if (text[i] == ',' && depth == 0)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }
        parts.Add(text[start..]);
        return parts;
    }

    /// <summary>Lädt einen Typ oder wirft eine Runtime-Ausnahme.</summary>
    public RuntimeType LoadType(string fullName)
        => FindType(fullName)
           ?? throw new HelixRuntimeException($"Der Typ '{fullName}' wurde in keinem geladenen Archiv gefunden.");

    /// <summary>Alle bisher geladenen Typen (für GC-Roots und Debugger).</summary>
    public IEnumerable<RuntimeType> LoadedTypes => _types.Values;

    /// <summary>Sucht eine Quelldatei in den Archiven (für den Debugger).</summary>
    public string? FindSource(string archiveRelativePath)
    {
        foreach (var archive in _archives)
        {
            var text = archive.TryReadSource(archiveRelativePath);
            if (text != null) return text;
        }
        return null;
    }

    /// <summary>Baut eine RuntimeType aus einer Typdefinition.</summary>
    /// <summary>
    /// Stellt einen synthetischen Runtime-Typ bereit (Container für zur
    /// Laufzeit erzeugten Bytecode — das HCS-Äquivalent zur DynamicMethod
    /// aus System.Reflection.Emit). Die Referenz-Tabellen werden nachträglich
    /// vom RuntimeTreeCompiler erweitert.
    /// </summary>
    public RuntimeType EnsureSyntheticType(string fullName)
    {
        if (_types.TryGetValue(fullName, out var cached)) return cached;
        var type = new RuntimeType(fullName, TypeFlags.Sealed | TypeFlags.Public)
        {
            Strings = Array.Empty<string>(),
            TypeRefs = Array.Empty<string>(),
            MethodRefTable = Array.Empty<MethodRefEntry>(),
            FieldRefTable = Array.Empty<FieldRefEntry>(),
        };
        _types[fullName] = type;
        return type;
    }

    private RuntimeType BuildType(TypeDefinition definition)
    {
        var type = new RuntimeType(definition.FullName, definition.Flags)
        {
            Strings = definition.Strings.ToArray(),
            TypeRefs = definition.TypeRefs.ToArray(),
            MethodRefTable = definition.MethodRefs,
            FieldRefTable = definition.FieldRefs,
        };

        // Registern, BEVOR die Basisklasse aufgelöst wird (bricht Kreise bei lazy Auflösung).
        _types[definition.FullName] = type;

        // Basisklasse ZUERST auflösen – die Feld-Slots müssen hinter den
        // geerbten Feldern beginnen (Instanzen tragen alle Felder der Kette).
        if (definition.BaseTypeRef.Length > 0)
        {
            type.Base = FindType(definition.BaseTypeRef);
        }
        foreach (string ifaceRef in definition.InterfaceRefs)
        {
            var iface = FindType(ifaceRef);
            if (iface != null) type.Interfaces.Add(iface);
        }

        int instanceSlot = type.Base?.InstanceFieldCount ?? 0;
        int staticSlot = 0;
        foreach (var fieldDef in definition.Fields)
        {
            bool isConst = fieldDef.Flags.HasFlag(MemberFlags.Const);
            if (isConst)
            {
                // const-Felder (enum-Konstanten!) tragen ihren Wert als
                // Konstante — kein Speicherplatz, aber per Name auffindbar.
                type.Fields.Add(new RuntimeField(fieldDef.Name, fieldDef.TypeRef, fieldDef.Flags, type, -1, -1)
                {
                    Constant = fieldDef.Constant,
                });
                continue;
            }

            int slot = -1, staticSlotOf = -1;
            if (fieldDef.Flags.HasFlag(MemberFlags.Static))
            {
                staticSlotOf = staticSlot++;
            }
            else
            {
                slot = instanceSlot++;
            }
            type.Fields.Add(new RuntimeField(fieldDef.Name, fieldDef.TypeRef, fieldDef.Flags, type, slot, staticSlotOf));
        }
        type.InstanceFieldCount = instanceSlot; // = geerbte + eigene Felder
        type.StaticFieldCount = staticSlot;
        type.StaticStorage = new object?[staticSlot];
        // Auch statische Primitive-Felder defaulten zu 0/false (wie in .NET).
        foreach (var feld in type.Fields)
        {
            // const-Felder sind implizit statisch, tragen aber keinen Slot (-1).
            if (!feld.IsStatic || feld.StaticSlot < 0) continue;
            var defaultValue = RuntimeType.DefaultValueFor(feld.TypeRef);
            if (defaultValue != null) type.StaticStorage[feld.StaticSlot] = defaultValue;
        }

        foreach (var methodDef in definition.Methods)
        {
            type.Methods.Add(new RuntimeMethod(
                methodDef.Name,
                methodDef.ReturnTypeRef,
                methodDef.ParamTypeRefs.ToArray(),
                methodDef.Flags,
                type,
                methodDef.LocalCount,
                methodDef.MaxStack,
                methodDef.Code,
                methodDef.Exceptions,
                methodDef.Lines,
                methodDef.LocalNames,
                methodDef.SourceFiles));
        }

        foreach (var propDef in definition.Properties)
        {
            type.Properties.Add(new RuntimeProperty(
                propDef.Name,
                propDef.TypeRef,
                propDef.Flags,
                type,
                type.Methods.FirstOrDefault(m => m.Name == propDef.GetterName),
                type.Methods.FirstOrDefault(m => m.Name == propDef.SetterName)));
        }

        return type;
    }

    public void Dispose()
    {
        foreach (var archive in _archives) archive.Dispose();
        _archives.Clear();
    }
}
