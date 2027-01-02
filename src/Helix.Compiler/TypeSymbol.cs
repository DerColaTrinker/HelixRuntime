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
    /// <summary>Voll qualifizierter Name ("Demo.Program", "int", "int[]").
    /// Bei generischen Definitionen mit Typparameter-Suffix ("Demo.List<T>").</summary>
    public string FullName { get; set; }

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

    /// <summary>true bei enums (benannte int-Konstanten).</summary>
    public bool IsEnum => Flags.HasFlag(Helix.Common.TypeFlags.Enum);

    /// <summary>
    /// Wertetypen werden bei Zuweisung KOPIERT und können nicht null sein
    /// (int, double, char, bool, enum). Referenztypen teilen die Referenz
    /// (string, Klassen, Arrays, Interfaces).
    /// </summary>
    public bool IsValueType
    {
        get
        {
            // Primitives (int, double, char, bool) sind immer Wertetypen.
            if (Primitive != HelixPrimitiveKind.None && Primitive != HelixPrimitiveKind.Void
                && Primitive != HelixPrimitiveKind.String && Primitive != HelixPrimitiveKind.Object)
                return true;
            if (IsEnum) return true;
            if (Flags.HasFlag(Helix.Common.TypeFlags.Struct)) return true;
            // Brückenklassen (Int32, Double, …) erben von System.ValueType.
            for (TypeSymbol? t = BaseType; t != null; t = t.BaseType)
            {
                if (t.FullName == "System.ValueType") return true;
            }
            return false;
        }
    }

    /// <summary>true bei Interfaces (nur Signaturen).</summary>
    public bool IsInterface => Flags.HasFlag(Helix.Common.TypeFlags.Interface);

    /// <summary>true bei Delegat-Typen ("delegate int Vergleich(...)").</summary>
    public bool IsDelegateType => Flags.HasFlag(Helix.Common.TypeFlags.Delegate);

    /// <summary>true bei Display-Klassen erfassender Lambdas (nicht serialisiert).</summary>
    public bool IsClosureClass { get; set; }

    /// <summary>true bei der generischen Definition ("class List<T>").</summary>
    public bool IsGenericDefinition => GenericParameters.Count > 0;

    /// <summary>true bei einer generischen Instanz ("List<int>").</summary>
    public bool IsGenericInstance => GenericArguments.Count > 0;

    /// <summary>true bei einem Typparameter (T in "class List<T>").</summary>
    public bool IsTypeParameter { get; private set; }

    /// <summary>Typparameter der generischen Definition (als Typ-Symbole).</summary>
    public List<TypeSymbol> GenericParameters { get; } = new();

    /// <summary>Typargumente der Instanz ("List<int>" -> [int]).</summary>
    public List<TypeSymbol> GenericArguments { get; } = new();

    /// <summary>Die generische Definition, von der diese Instanz abstammt.</summary>
    public TypeSymbol? GenericDefinition { get; private set; }

    /// <summary>Fabrik für Typparameter-Symbole.</summary>
    public static TypeSymbol TypeParameter(string name)
        => new(name, HelixPrimitiveKind.None, null, false, null, null) { IsTypeParameter = true };

    // Memoisierung generischer Instanzen (pro Kompilierung; wird im
    // Binder-Konstruktor zurückgesetzt). Nötig für rekursive Sichten:
    // Span<T>.AsReadOnly() -> ReadOnlySpan<T>, dessen Slice() wiederum
    // ReadOnlySpan<T> liefert — ohne Cache würde die Instanziierung
    // endlos rekursieren.
    private static readonly Dictionary<string, TypeSymbol> instanceCache = new();

    // Instanz-Shells, deren Definition zur Erstellungszeit noch keine
    // Member hatte (siehe GenericInstance).
    private static readonly List<(TypeSymbol Definition, TypeSymbol Instance, Dictionary<string, TypeSymbol> Map)> pendingInstances = new();

    /// <summary>Leert den Instanzen-Cache (am Anfang jeder Kompilierung).</summary>
    public static void ResetInstanceCache()
    {
        instanceCache.Clear();
        pendingInstances.Clear();
    }

    /// <summary>
    /// Füllt alle Instanz-Shells, deren Definition inzwischen ihre Member
    /// hat (Aufruf nach der vollständigen Typ-Deklaration, vor dem Binden
    /// der Rümpfe).
    /// </summary>
    public static void FillPendingInstances()
    {
        // For-Schleife: FillInstance kann NESTED generische Instanzen
        // erzeugen, die die Liste während des Durchlaufs verlängern.
        // Zwei Fälle:
        //   a) Ganz leere Shell + vollständige Definition -> komplett füllen.
        //   b) Shell hat Member, aber die Definition bekam ihre Interfaces
        //      erst später (Import-Reihenfolge) -> Interfaces nachziehen.
        // Noch nicht füllbare Shells bleiben gemeldet — ein späterer Aufruf
        // (z. B. in BindBodies) füllt sie.
        for (int i = 0; i < pendingInstances.Count; i++)
        {
            var (definition, instance, map) = pendingInstances[i];
            bool isEmptyShell = instance.Methods.Count == 0 && instance.Fields.Count == 0 && instance.Properties.Count == 0;
            bool interfacesFehlen = instance.Interfaces.Count == 0 && definition.Interfaces.Count > 0;
            if (isEmptyShell && (definition.Methods.Count > 0 || definition.Fields.Count > 0))
            {
                FillInstance(definition, instance, map);
                pendingInstances.RemoveAt(i);
                i--;
            }
            else if (interfacesFehlen)
            {
                foreach (var iface in definition.Interfaces)
                {
                    instance.Interfaces.Add(SubstituteType(iface, map));
                }
                pendingInstances.RemoveAt(i);
                i--;
            }
        }
    }


    /// <summary>
    /// Erzeugt eine instanziierte Kopie der generischen Definition mit
    /// substituierten Member-Typen. Die Bodies der Member werden geteilt.
    /// </summary>

    public static TypeSymbol GenericInstance(TypeSymbol definition, List<TypeSymbol> arguments)
    {
        string argsText = string.Join(", ", arguments.Select(a => a.FullName));
        string fullName = definition.FullName[..definition.FullName.IndexOf('<')] + "<" + argsText + ">";

        // Cache-Hit: dieselbe Instanz zurückgeben (bricht Rekursionszyklen).
        if (instanceCache.TryGetValue(fullName, out var existing)) return existing;

        var instance = new TypeSymbol(fullName, HelixPrimitiveKind.None, null,
            definition.IsExternal, definition.ExternalDefinition, definition.Declaration)
        {
            Namespace = definition.Namespace,
            Flags = definition.Flags & ~Helix.Common.TypeFlags.Enum,
            BaseType = definition.BaseType,
        };
        // VOR dem Kopieren der Member registrieren — rekursive
        // Mitgliedstypen treffen dann auf den Cache statt neu zu bauen.
        instanceCache[fullName] = instance;
        instance.GenericDefinition = definition;
        instance.GenericArguments.AddRange(arguments);

        // Typparameter -> Argumente (für die Substitution).
        var map = new Dictionary<string, TypeSymbol>();
        for (int i = 0; i < definition.GenericParameters.Count; i++)
        {
            map[definition.GenericParameters[i].FullName] = arguments[i];
        }

        // Instance-Shell merken: Hat die Definition ihre Member noch NICHT
        // deklariert (Instanz wurde während der Deklarationsphase erzeugt,
        // z. B. als Feldtyp in einer früher deklarierten Klasse), wird die
        // Instanz erst nach der vollständigen Deklaration aufgefüllt
        // (FillPendingInstances). Sonst: sofort kopieren.
        pendingInstances.Add((definition, instance, map));
        if (definition.Methods.Count > 0 || definition.Fields.Count > 0)
        {
            FillInstance(definition, instance, map);
        }
        return instance;
    }

    /// <summary>Kopiert Felder/Methoden/Properties der Definition in die Instanz (substituiert).</summary>
    private static void FillInstance(TypeSymbol definition, TypeSymbol instance, Dictionary<string, TypeSymbol> map)
    {
        // Felder kopieren (Slots bleiben gleich – gleiche Reihenfolge).
        foreach (var field in definition.Fields)
        {
            var copy = new FieldSymbol(field.Name, SubstituteType(field.Type, map),
                field.Flags, instance)
            {
                ConstValue = field.ConstValue,
                Slot = field.Slot,
                StaticSlot = field.StaticSlot,
                IsBackingField = field.IsBackingField,
            };
            if (propagateBacking(instance, field, copy)) { }
            instance.Fields.Add(copy);
        }

        // Methoden kopieren (Bodies geteilt).
        foreach (var method in definition.Methods)
        {
            var copy = new MethodSymbol(method.Name, SubstituteType(method.ReturnType, map),
                method.Flags, instance, method.Body)
            {
                BaseArguments = method.BaseArguments,
                ResolvedBaseCtor = method.ResolvedBaseCtor,
                TotalLocalSlots = method.TotalLocalSlots,
                IsParams = method.IsParams,
            };
            foreach (var param in method.Parameters)
            {
                copy.Parameters.Add(new ParameterSymbol(param.Name, SubstituteType(param.Type, map))
                {
                    Slot = param.Slot,
                    DefaultValue = param.DefaultValue,
                });
            }
            copy.LocalNameList.AddRange(method.LocalNameList);
            copy.StaticInitializers.AddRange(method.StaticInitializers);
            copy.InstanceInitializers.AddRange(method.InstanceInitializers);
            instance.Methods.Add(copy);
        }

        // Properties kopieren (Accessoren sind die Methoden-Copies).
        foreach (var prop in definition.Properties)
        {
            var copy = new PropertySymbol(prop.Name, SubstituteType(prop.Type, map),
                prop.Flags, instance, prop.IsIndexer,
                prop.IndexType != null ? SubstituteType(prop.IndexType, map) : null)
            {
                Getter = instance.Methods.FirstOrDefault(m => m.Name == prop.GetterName),
                Setter = instance.Methods.FirstOrDefault(m => m.Name == prop.SetterName),
            };
            if (prop.BackingField != null)
            {
                copy.BackingField = instance.Fields.FirstOrDefault(f => f.Name == prop.BackingField.Name);
            }
            instance.Properties.Add(copy);
        }

        // Interfaces substituieren.
        foreach (var iface in definition.Interfaces)
        {
            instance.Interfaces.Add(SubstituteType(iface, map));
        }

    }

    private static bool propagateBacking(TypeSymbol instance, FieldSymbol original, FieldSymbol copy) => false;

    /// <summary>Substituiert Typparameter in einem Typ (rekursiv für Arrays/generische Typen).</summary>
    public static TypeSymbol SubstituteType(TypeSymbol type, Dictionary<string, TypeSymbol> map)
    {
        if (type.IsTypeParameter && map.TryGetValue(type.FullName, out var argument)) return argument;
        if (type.IsArray)
        {
            var element = SubstituteType(type.ElementType!, map);
            // WICHTIG: Der Name des ARRAY-Typs ist element + "[]" (nicht der
            // Elementname allein) — sonst vergleicht die Überladungsprüfung
            // "int[]" mit "int" und findet keine Konstruktoren mehr.
            return TypeSymbol.ArrayType(element.FullName + "[]", element);
        }
        if (type.IsGenericDefinition && map.Count > 0)
        {
            // Rohe generische Definition als Member-Typ ("IEnumerator<T>"
            // in IEnumerable<T>): mit den Umgebungs-Argumenten instanziieren,
            // sonst wäre der Member-Typ nie substituierbar. Parameter ohne
            // Treffer in der Map bleiben unverändert (Identität).
            var definitionArgs = type.GenericParameters
                .Select(p => map.TryGetValue(p.FullName, out var a) ? a : p).ToList();
            return GenericInstance(type, definitionArgs);
        }
        if (type.IsGenericInstance)
        {
            var newArgs = type.GenericArguments.Select(a => SubstituteType(a, map)).ToList();
            return GenericInstance(type.GenericDefinition!, newArgs);
        }
        return type;
    }

    /// <summary>Die direkt implementierten bzw. geerbten Interfaces.</summary>
    public List<TypeSymbol> Interfaces { get; } = new();

    /// <summary>true, wenn der Typ aus einer referenzierten Bibliothek kommt.</summary>
    public bool IsExternal { get; }

    /// <summary>Bei externen Typen: die geladene Definition aus dem Archiv.</summary>
    public Helix.Common.TypeDefinition? ExternalDefinition { get; }

    /// <summary>Bei internen Typen: der Syntaxknoten der Deklaration.</summary>
    public ClassDeclarationSyntax? Declaration { get; }

    /// <summary>Bei internen Interfaces: der Syntaxknoten der Deklaration.</summary>
    public InterfaceDeclarationSyntax? InterfaceDeclaration { get; set; }

    /// <summary>Namespace + Usings der Interface-Datei (für die Member-Bindung).</summary>
    public (string Namespace, List<string> Usings) InterfaceFileScope;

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

    /// <summary>Fabrik für externe Klassen (aus referenzierten Archiven).</summary>
    public static TypeSymbol ExternalClass(Helix.Common.TypeDefinition definition)
        => new(definition.FullName, HelixPrimitiveKind.None, null, true, definition, null)
        {
            Flags = definition.Flags,
        };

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

    public override string Name { get => FullName[(FullName.LastIndexOf('.') + 1)..]; set { } }
    public override string KindName => IsArray ? "Arraytyp" : IsPrimitive ? "Primitiver Typ" : "Klasse";

    /// <summary>
    /// Prüft, ob dieser Typ von "other" erbt (inkl. Identität) ODER das
    /// Interface "other" implementiert (auch über Basisklassen hinweg).
    /// </summary>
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
        if (other.IsInterface)
        {
            for (TypeSymbol? t = this; t != null; t = t.BaseType)
            {
                foreach (var iface in t.Interfaces)
                {
                    if (InterfaceInherits(iface, other)) return true;
                }
            }
        }
        return false;
    }

    private static bool InterfaceInherits(TypeSymbol iface, TypeSymbol target)
    {
        if (iface.FullName == target.FullName) return true;
        foreach (var b in iface.Interfaces)
        {
            if (InterfaceInherits(b, target)) return true;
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

    /// <summary>Findet ein Feld in der Vererbungskette (Interfaces haben keine Felder).</summary>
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

    /// <summary>Findet eine Property in der Vererbungskette oder in Interfaces.</summary>
    public PropertySymbol? FindProperty(string name)
    {
        var visited = new HashSet<TypeSymbol>();
        for (TypeSymbol? t = this; t != null; t = t.BaseType)
        {
            if (!visited.Add(t)) continue;
            foreach (var p in t.Properties)
            {
                if (p.Name == name) return p;
            }
            foreach (var iface in t.Interfaces)
            {
                var found = FindInterfaceProperty(iface, name, visited);
                if (found != null) return found;
            }
        }
        return null;
    }

    private static PropertySymbol? FindInterfaceProperty(TypeSymbol iface, string name, HashSet<TypeSymbol> visited)
    {
        if (!visited.Add(iface)) return null;
        foreach (var p in iface.Properties)
        {
            if (p.Name == name) return p;
        }
        foreach (var b in iface.Interfaces)
        {
            var found = FindInterfaceProperty(b, name, visited);
            if (found != null) return found;
        }
        return null;
    }

    public override string ToString() => FullName;
}
