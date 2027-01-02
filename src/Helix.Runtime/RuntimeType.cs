using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Eine geladene Klasse der VM. Entsteht aus einer TypeDefinition des
/// Archivs (lazy: erst wenn der Typ erstmals gebraucht wird).
/// Enthält zusätzlich die Auflösungs-Caches für die Methoden-/Feld-/Typ-
/// Referenzen, die im Bytecode per Index benutzt werden.
/// </summary>
public sealed class RuntimeType
{
    public string FullName { get; }
    public TypeFlags Flags { get; }
    public RuntimeType? Base { get; internal set; }

    public List<RuntimeField> Fields { get; } = new();
    public List<RuntimeMethod> Methods { get; } = new();
    public List<RuntimeProperty> Properties { get; } = new();

    /// <summary>
    /// Der Feld-Standard für Primitives wie in .NET: Zahlen und bool
    /// defaulten zu 0/false (statt null) — Zähler-Felder ohne Initializer
    /// verhalten sich sonst still falsch ("null + 1"). Referenz-Felder
    /// bleiben null.
    /// </summary>
    public static object? DefaultValueFor(string typeRef) => typeRef switch
    {
        "int" or "byte" => 0,
        "long" => 0L,
        "double" => 0.0,
        "bool" => false,
        "char" => '\0',
        _ => null,
    };

    /// <summary>Die direkt implementierten bzw. geerbten Interfaces.</summary>
    public List<RuntimeType> Interfaces { get; } = new();

    /// <summary>String-Tabelle der Typdatei (für LdcStr und CallIntr-Namen).</summary>
    public string[] Strings { get; internal set; } = Array.Empty<string>();

    /// <summary>Typverweis-Tabelle der Typdatei.</summary>
    public string[] TypeRefs { get; internal set; } = Array.Empty<string>();

    /// <summary>Referenztabellen aus der Typdatei (für lazy Auflösung).</summary>
    public IReadOnlyList<MethodRefEntry> MethodRefTable { get; internal set; } = Array.Empty<MethodRefEntry>();
    public IReadOnlyList<FieldRefEntry> FieldRefTable { get; internal set; } = Array.Empty<FieldRefEntry>();

    /// <summary>Speicher für statische Felder (Index = StaticSlot).</summary>
    public object?[] StaticStorage { get; internal set; } = Array.Empty<object?>();

    /// <summary>Statische Initialisierung: 0 = offen, 1 = läuft, 2 = fertig.</summary>
    public int StaticInitState { get; internal set; }

    // Auflösungs-Caches (Index in die Referenztabellen -> gelöstes Symbol):
    private readonly Dictionary<int, RuntimeMethod> _methodRefCache = new();
    private readonly Dictionary<int, RuntimeField> _fieldRefCache = new();
    private readonly Dictionary<int, RuntimeType?> _typeRefCache = new();

    public RuntimeType(string fullName, TypeFlags flags)
    {
        FullName = fullName;
        Flags = flags;
    }

    public bool IsStaticClass => Flags.HasFlag(TypeFlags.Static);
    public bool IsAbstractClass => Flags.HasFlag(TypeFlags.Abstract);
    public bool IsEnum => Flags.HasFlag(TypeFlags.Enum);

    /// <summary>Structs: immutable Wertetypen (Zuweisung kopiert via Copy-Semantik).</summary>
    public bool IsStruct => Flags.HasFlag(TypeFlags.Struct);

    /// <summary>Delegat-Typen ("delegate int Vergleich(...)") – Signaturträger.</summary>
    public bool IsDelegate => Flags.HasFlag(TypeFlags.Delegate);

    /// <summary>Wertetypen werden bei Zuweisung kopiert und können nicht null sein.</summary>
    public bool IsValueType => IsEnum || IsStruct
        || (FullName is "int" or "long" or "float" or "byte" or "double" or "char" or "bool");

    /// <summary>Anzahl Instanz-Feld-Slots (größter Slot + 1).</summary>
    public int InstanceFieldCount { get; internal set; }

    /// <summary>
    /// Sucht ein Instanzfeld per Name in der Vererbungskette (z. B. das
    /// "stackTrace"-Feld von System.Exception in Unterklassen).
    /// </summary>
    public RuntimeField? FindFieldInChain(string name)
    {
        for (RuntimeType? t = this; t != null; t = t.Base)
        {
            foreach (var f in t.Fields)
            {
                if (f.Name == name && !f.Flags.HasFlag(Common.MemberFlags.Static)) return f;
            }
        }
        return null;
    }

    /// <summary>Anzahl statischer Feld-Slots.</summary>
    public int StaticFieldCount { get; internal set; }

    /// <summary>Findet eine Methode per Name + exakter Parametertypen; Fallback: Name + Anzahl.</summary>
    public RuntimeMethod? FindMethod(string name, IReadOnlyList<string> paramTypeRefs)
    {
        // Typparameter-Namen dieser generischen Definition ("T" bei
        // "OrderedSequence<T>") — sie sind Wildcards im Signatur-Match.
        HashSet<string>? typeParameters = null;
        int lt = FullName.IndexOf('<');
        if (lt > 0 && FullName.EndsWith(">"))
        {
            typeParameters = new HashSet<string>();
            foreach (var arg in ArchiveSet.SplitGenericArgs(FullName[(lt + 1)..^1]))
            {
                typeParameters.Add(arg.Trim());
            }
        }

        foreach (var m in Methods)
        {
            if (m.Name == name && m.MatchesSignature(paramTypeRefs, typeParameters)) return m;
        }
        // Fallback: eindeutige Methode mit gleichem Namen und gleicher Anzahl Parameter.
        RuntimeMethod? fallback = null;
        foreach (var m in Methods)
        {
            if (m.Name == name && m.ParamTypeRefs.Length == paramTypeRefs.Count)
            {
                if (fallback != null) return null; // mehrdeutig
                fallback = m;
            }
        }
        return fallback;
    }

    /// <summary>
    /// Virtueller Dispatch: Methode anhand Name + Signatur ab der tatsächlichen
    /// Laufzeitklasse aufwärts suchen (bis zur Wurzel).
    /// </summary>
    public RuntimeMethod? FindMethodInChain(string name, IReadOnlyList<string> paramTypeRefs)
    {
        for (RuntimeType? t = this; t != null; t = t.Base)
        {
            var found = t.FindMethod(name, paramTypeRefs);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>
    /// Prüft, ob "other" von diesem Typ erbt (oder identisch ist) ODER das
    /// Interface "this" implementiert (auch über Basisklassen hinweg).
    /// </summary>
    public bool IsAssignableFrom(RuntimeType? other)
    {
        var visited = new HashSet<RuntimeType>();
        for (RuntimeType? t = other; t != null; t = t.Base)
        {
            if (ReferenceEquals(t, this)) return true;
            foreach (var iface in t.Interfaces)
            {
                if (InterfaceInherits(iface, this, visited)) return true;
            }
        }
        return false;
    }

    private static bool InterfaceInherits(RuntimeType iface, RuntimeType target, HashSet<RuntimeType> visited)
    {
        if (!visited.Add(iface)) return false;
        if (ReferenceEquals(iface, target) || iface.FullName == target.FullName) return true;
        foreach (var b in iface.Interfaces)
        {
            if (InterfaceInherits(b, target, visited)) return true;
        }
        return false;
    }

    /// <summary>
    /// Statische Initialisierung sicherstellen: Basisklasse zuerst, dann der
    /// eigene .cctor. Rekursiver Aufruf während der Initialisierung wird ignoriert
    /// (wie in C#: der Typ gilt dann als "teilweise initialisiert").
    /// </summary>
    public void EnsureInitialized(VirtualMachine vm)
    {
        if (StaticInitState != 0) return;
        StaticInitState = 1;
        Base?.EnsureInitialized(vm);
        var cctor = Methods.FirstOrDefault(m => m.IsStaticConstructor);
        if (cctor?.Code != null)
        {
            vm.ExecuteMethod(cctor, Array.Empty<object?>());
        }
        StaticInitState = 2;
    }

    // ---- Lazy Referenz-Auflösung ----------------------------------------

    /// <summary>Liefert den rohen Typnamen eines Typverweis-Index (z. B. "int" oder "Demo.Person").</summary>
    public string TypeRefName(int refIndex)
        => refIndex >= 0 && refIndex < TypeRefs.Length ? TypeRefs[refIndex] : "";

    /// <summary>
    /// Löst eine Methoden-Referenz (Index) in eine konkrete Methode auf.
    /// Parametertypen werden als rohe Typnamen verglichen (Primitive wie
    /// "string" sind keine Klassen und brauchen keine Auflösung).
    /// </summary>
    public RuntimeMethod? ResolveMethodRef(ArchiveSet archives, int refIndex)
    {
        if (_methodRefCache.TryGetValue(refIndex, out var cached)) return cached;
        if (refIndex < 0 || refIndex >= MethodRefTable.Count) return null;
        var entry = MethodRefTable[refIndex];
        var targetType = archives.FindType(TypeRefName(entry.TypeRefIndex));
        if (targetType is null) return null;
        var paramRefs = entry.ParamTypeRefIndices
            .Select(i => TypeRefName(i))
            .ToArray();
        var method = targetType.FindMethod(entry.Name, paramRefs);
        _methodRefCache[refIndex] = method!;
        return method;
    }

    /// <summary>Löst eine Feld-Referenz (Index) in ein konkretes Feld auf.</summary>
    public RuntimeField? ResolveFieldRef(ArchiveSet archives, int refIndex)
    {
        if (_fieldRefCache.TryGetValue(refIndex, out var cached)) return cached;
        if (refIndex < 0 || refIndex >= FieldRefTable.Count) return null;
        var entry = FieldRefTable[refIndex];
        var targetType = ResolveTypeRef(archives, entry.TypeRefIndex);
        if (targetType is null) return null;
        var field = targetType.Fields.FirstOrDefault(f => f.Name == entry.Name);
        _fieldRefCache[refIndex] = field!;
        return field;
    }

    /// <summary>Löst einen Typverweis (Index) in einen RuntimeType auf (nur Klassen; Primitive → null).</summary>
    public RuntimeType? ResolveTypeRef(ArchiveSet archives, int refIndex)
    {
        if (_typeRefCache.TryGetValue(refIndex, out var cached)) return cached;
        if (refIndex < 0 || refIndex >= TypeRefs.Length) return null;
        var resolved = archives.FindType(TypeRefs[refIndex]);
        _typeRefCache[refIndex] = resolved;
        return resolved;
    }
}
