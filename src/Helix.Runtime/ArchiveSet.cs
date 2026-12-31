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
            foreach (string typeName in archive.TypeNames)
            {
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

        foreach (var archive in _archives)
        {
            var definition = archive.TryReadType(fullName);
            if (definition is null) continue;

            var type = BuildType(definition);
            _types[fullName] = type;
            return type;
        }
        return null;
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

        int instanceSlot = type.Base?.InstanceFieldCount ?? 0;
        int staticSlot = 0;
        foreach (var fieldDef in definition.Fields)
        {
            bool isConst = fieldDef.Flags.HasFlag(MemberFlags.Const);
            if (isConst) continue; // const-Felder haben keinen Speicherplatz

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
