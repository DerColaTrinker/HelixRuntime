using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Der Binder führt die semantische Analyse durch:
///
///   1. Typen deklarieren (intern aus dem Quellcode, extern aus referenzierten
///      .lib.hxa-Archiven) und in einer Namens-Tabelle registrieren.
///   2. Basisklassen auflösen und Vererbungsregeln prüfen.
///   3. Member deklarieren (Felder, Methoden, Konstruktoren, Properties),
///      Modifier prüfen, Slots für Felder/Lokale vergeben, Standard-Konstruktoren
///      und Auto-Property-Backing-Fields erzeugen.
///   4. Methodenrüpfe binden: Namen auflösen, Typen prüfen, Konvertierungen
///      und Zugriffsrechte kontrollieren. Der AST wird dabei annotiert
///      (BoundType/BoundSymbol), damit der Emitter direkt loslegen kann.
///   5. Einstiegspunkt (static Main) finden.
///
/// Fehler laufen als Diagnosen mit Datei/Zeile in den DiagnosticBag.
/// </summary>
public sealed class HelixBinder
{
    private readonly List<CompilationUnitSyntax> _units;
    private readonly List<ArchiveReader> _references;
    private readonly DiagnosticBag _diag;

    // Alle bekannten Typen, aufgeteilt nach Quelle: intern gewinnt bei Namenskonflikt.
    private readonly Dictionary<string, TypeSymbol> _internalByName = new();
    private readonly Dictionary<string, TypeSymbol> _externalByName = new();
    private readonly List<TypeSymbol> _internalTypes = new();

    // Für jede Klasse: ihr Namespace und die usings ihrer Datei.
    private readonly Dictionary<ClassDeclarationSyntax, (string Namespace, List<string> Usings)> _classFile = new();

    // Primitive (je Binder-Instanz einmalig erzeugt):
    private readonly TypeSymbol _intType;
    private readonly TypeSymbol _boolType;
    private readonly TypeSymbol _stringType;
    private readonly TypeSymbol _objectType;
    private readonly TypeSymbol _voidType;

    /// <summary>Die Klasse "System.Object" (intern oder extern) – Wurzel der Vererbung.</summary>
    public TypeSymbol? SystemObjectClass { get; private set; }

    /// <summary>Die Klasse "System.Exception" (intern oder extern), für throw/catch-Prüfungen.</summary>
    public TypeSymbol? ExceptionClass { get; private set; }

    /// <summary>Gefundener Einstiegspunkt (statische Main-Methode) oder null.</summary>
    public MethodSymbol? EntryPoint { get; private set; }

    /// <summary>Alle intern (aus Quellcode) deklarierten Klassen.</summary>
    public IReadOnlyList<TypeSymbol> InternalTypes => _internalTypes;

    // Primitive-Typen für den ExpressionBinder (einmalig erzeugt):
    public TypeSymbol IntType => _intType;
    public TypeSymbol BoolType => _boolType;
    public TypeSymbol StringType => _stringType;
    public TypeSymbol ObjectType => _objectType;
    public TypeSymbol VoidType => _voidType;

    public HelixBinder(List<CompilationUnitSyntax> units, List<ArchiveReader> references, DiagnosticBag diagnostics)
    {
        _units = units;
        _references = references;
        _diag = diagnostics;

        _intType = TypeSymbol.CreatePrimitive("int", HelixPrimitiveKind.Int);
        _boolType = TypeSymbol.CreatePrimitive("bool", HelixPrimitiveKind.Bool);
        _stringType = TypeSymbol.CreatePrimitive("string", HelixPrimitiveKind.String);
        _objectType = TypeSymbol.CreatePrimitive("object", HelixPrimitiveKind.Object);
        _voidType = TypeSymbol.CreatePrimitive("void", HelixPrimitiveKind.Void);
    }

    // ==================================================================
    // Öffentliche API
    // ==================================================================

    public void Bind()
    {
        ImportExternalTypes();
        DeclareInternalTypes();

        // Erst jetzt sind alle Typen bekannt – die Wurzel- und Ausnahmeklassen
        // können intern (BCL-Kompilierung) oder extern (App-Kompilierung) sein.
        SystemObjectClass = TryResolveTypeName("System.Object");
        ExceptionClass = TryResolveTypeName("System.Exception");

        ResolveBaseTypes();
        ImportExternalMembers();
        DeclareMembers();
        ValidateOverrides();
        BindBodies();
        FindEntryPoint();
    }

    /// <summary>Löst einen geschriebenen Typnamen auf (Primitives, intern, extern, Arrays).</summary>
    public TypeSymbol? TryResolveTypeName(string written)
    {
        switch (written)
        {
            case "int": return _intType;
            case "bool": return _boolType;
            case "string": return _stringType;
            case "object": return _objectType;
            case "void": return _voidType;
        }

        if (written.EndsWith("[]", StringComparison.Ordinal))
        {
            var elem = TryResolveTypeName(written[..^2]);
            if (elem is null || elem.Primitive == HelixPrimitiveKind.Void) return null;
            return TypeSymbol.ArrayType(written, elem);
        }

        if (_internalByName.TryGetValue(written, out var internalType)) return internalType;
        if (_externalByName.TryGetValue(written, out var externalType)) return externalType;
        return null;
    }

    // ==================================================================
    // Phase 1: Externe Typen importieren
    // ==================================================================

    private void ImportExternalTypes()
    {
        foreach (var reference in _references)
        {
            foreach (string typeName in reference.TypeNames)
            {
                var definition = reference.TryReadType(typeName);
                if (definition is null) continue;
                if (_externalByName.ContainsKey(typeName))
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2001",
                        $"Der Typ '{typeName}' ist in mehreren referenzierten Bibliotheken vorhanden.", SourceSpan.None);
                    continue;
                }
                _externalByName[typeName] = TypeSymbol.ExternalClass(definition);
            }
        }

        // SystemObjectClass/ExceptionClass werden nach DeclareInternalTypes gesetzt.
    }

    /// <summary>Nachdem alle Typen bekannt sind: Member der externen Typen einlesen.</summary>
    private void ImportExternalMembers()
    {
        foreach (var type in _externalByName.Values)
        {
            var def = type.ExternalDefinition!;
            foreach (var fieldDef in def.Fields)
            {
                var fieldType = TryResolveTypeName(fieldDef.TypeRef);
                if (fieldType is null) continue;
                type.Fields.Add(new FieldSymbol(fieldDef.Name, fieldType, fieldDef.Flags, type));
            }
            foreach (var methodDef in def.Methods)
            {
                var returnType = TryResolveTypeName(methodDef.ReturnTypeRef);
                if (returnType is null) continue;
                var method = new MethodSymbol(methodDef.Name, returnType, methodDef.Flags, type, body: null);
                foreach (string paramRef in methodDef.ParamTypeRefs)
                {
                    var paramType = TryResolveTypeName(paramRef);
                    if (paramType is null) { method = null!; break; }
                    method.Parameters.Add(new ParameterSymbol("p" + method.Parameters.Count, paramType));
                }
                if (method != null) type.Methods.Add(method);
            }
            foreach (var propDef in def.Properties)
            {
                var propType = TryResolveTypeName(propDef.TypeRef);
                if (propType is null) continue;
                // Indexer erkennen: Sie heißen intern immer "Item"; den
                // Indextyp lesen wir aus dem Parameter des getters.
                bool isIndexer = propDef.Name == "Item";
                var prop = new PropertySymbol(propDef.Name, propType, propDef.Flags, type, isIndexer);
                prop.Getter = type.Methods.FirstOrDefault(m => m.Name == propDef.GetterName);
                prop.Setter = type.Methods.FirstOrDefault(m => m.Name == propDef.SetterName);
                if (isIndexer)
                {
                    prop.IndexType = prop.Getter?.Parameters.FirstOrDefault()?.Type
                                     ?? prop.Setter?.Parameters.FirstOrDefault()?.Type;
                }
                type.Properties.Add(prop);
            }
        }

        // Basisklassen der externen Typen auflösen (Vererbungskette über Archive hinweg).
        foreach (var type in _externalByName.Values)
        {
            string baseRef = type.ExternalDefinition!.BaseTypeRef;
            if (baseRef.Length == 0) continue;
            type.BaseType = TryResolveTypeName(baseRef);
        }
    }

    // ==================================================================
    // Phase 2: Interne Typen deklarieren
    // ==================================================================

    private void DeclareInternalTypes()
    {
        foreach (var unit in _units)
        {
            var usingNames = unit.Usings.Select(u => u.Name).ToList();
            foreach (var ns in unit.Namespaces)
            {
                // Prefix "" – CollectNamespaceTypes hängt den Namespace-Namen
                // selbst an (sonst würde "System.System" entstehen).
                CollectNamespaceTypes(ns, "", usingNames);
            }
            foreach (var classDecl in unit.Classes)
            {
                DeclareClass(classDecl, "", usingNames);
            }
        }
    }

    private void CollectNamespaceTypes(NamespaceDeclarationSyntax ns, string prefix, List<string> usings)
    {
        string fullName = prefix.Length == 0 ? ns.Name : prefix + "." + ns.Name;
        foreach (var classDecl in ns.Classes) DeclareClass(classDecl, fullName, usings);
        foreach (var nested in ns.Nested) CollectNamespaceTypes(nested, fullName, usings);
    }

    private void DeclareClass(ClassDeclarationSyntax classDecl, string ns, List<string> usings)
    {
        string fullName = ns.Length == 0 ? classDecl.Name : ns + "." + classDecl.Name;
        if (_internalByName.ContainsKey(fullName))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2002",
                $"Der Typ '{fullName}' ist bereits deklariert.", classDecl.Span);
            return;
        }

        classDecl.SetFullName(fullName);
        var flags = ClassFlagsFromSyntax(classDecl);
        var type = TypeSymbol.InternalClass(fullName, ns, classDecl);
        type.Flags = flags;
        _internalByName[fullName] = type;
        _internalTypes.Add(type);
        _classFile[classDecl] = (ns, usings);
    }

    private static TypeFlags ClassFlagsFromSyntax(ClassDeclarationSyntax classDecl)
    {
        var flags = TypeFlags.Internal;
        foreach (var mod in classDecl.Modifiers)
        {
            flags |= mod.Kind switch
            {
                HelixTokenKind.PublicKw => TypeFlags.Public,
                HelixTokenKind.InternalKw => TypeFlags.Internal,
                HelixTokenKind.AbstractKw => TypeFlags.Abstract,
                HelixTokenKind.SealedKw => TypeFlags.Sealed,
                HelixTokenKind.StaticKw => TypeFlags.Static,
                _ => 0,
            };
        }
        return flags;
    }

    // ==================================================================
    // Phase 3: Basisklassen auflösen
    // ==================================================================

    private void ResolveBaseTypes()
    {
        foreach (var type in _internalTypes)
        {
            var decl = type.Declaration!;
            var (ns, usings) = _classFile[decl];

            if (decl.BaseName is null)
            {
                type.BaseType = DefaultBase(type);
                continue;
            }

            var baseType = ResolveWrittenName(decl.BaseName, ns, usings);
            if (baseType is null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2003",
                    $"Der Basistyp '{decl.BaseName}' wurde nicht gefunden.", decl.Span);
                continue;
            }

            // "class X : object" bedeutet dasselbe wie "class X { }".
            if (baseType.Primitive == HelixPrimitiveKind.Object)
            {
                type.BaseType = DefaultBase(type);
                continue;
            }

            if (!baseType.IsClass)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2004",
                    $"Von '{baseType.FullName}' kann nicht geerbt werden (nur Klassen).", decl.Span);
                continue;
            }
            if (baseType.IsSealedClass)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2005",
                    $"Von der versiegelten Klasse '{baseType.FullName}' kann nicht geerbt werden.", decl.Span);
                continue;
            }
            if (baseType.IsStaticClass)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2006",
                    $"Von der statischen Klasse '{baseType.FullName}' kann nicht geerbt werden.", decl.Span);
                continue;
            }

            // Zyklen erkennen (A erbt von B erbt von A).
            var visited = new HashSet<TypeSymbol>();
            for (TypeSymbol? walk = baseType; walk != null; walk = walk.BaseType)
            {
                if (!visited.Add(walk)) break;
                if (ReferenceEquals(walk, type))
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2007",
                        $"Zirkuläre Vererbung: '{type.FullName}' erbt (indirekt) von sich selbst.", decl.Span);
                    type.BaseType = null;
                    break;
                }
            }

            type.BaseType = baseType;
        }
    }

    private TypeSymbol? DefaultBase(TypeSymbol type)
    {
        if (type.FullName == "System.Object") return null; // Wurzeltyp (BCL-kompilierung)
        return SystemObjectClass;
    }

    // ==================================================================
    // Phase 4: Member deklarieren
    // ==================================================================

    private void DeclareMembers()
    {
        foreach (var type in _internalTypes)
        {
            DeclareMembersOfType(type);
        }
    }

    private void DeclareMembersOfType(TypeSymbol type)
    {
        var decl = type.Declaration!;
        var (ns, usings) = _classFile[decl];

        ValidateClassModifiers(type, decl);

        foreach (var memberDecl in decl.Members)
        {
            switch (memberDecl)
            {
                case FieldDeclarationSyntax fieldDecl:
                    DeclareFields(type, fieldDecl, ns, usings);
                    break;
                case MethodDeclarationSyntax methodDecl:
                    DeclareMethod(type, methodDecl, ns, usings);
                    break;
                case ConstructorDeclarationSyntax ctorDecl:
                    DeclareConstructor(type, ctorDecl, ns, usings);
                    break;
                case PropertyDeclarationSyntax propDecl:
                    DeclareProperty(type, propDecl, ns, usings);
                    break;
            }
        }

        // Slots in einem Durchlauf vergeben – in exakt derselben Reihenfolge,
        // in der die Runtime sie aus der .hxt-Datei liest (Deklarationsreihenfolge).
        // Instanz-Slots beginnen HINTER den geerbten Feldern der Basisklasse,
        // damit Objekte der Unterklasse alle Felder (geerbt + eigene) tragen.
        int instanceSlot = type.BaseType?.TotalInstanceFieldCount ?? 0;
        int staticSlot = 0;
        foreach (var field in type.Fields)
        {
            if (field.IsConst) continue;
            if (field.IsStatic) field.StaticSlot = staticSlot++;
            else field.Slot = instanceSlot++;
        }

        // Standard-Konstruktor erzeugen, wenn keiner existiert (nicht bei statischen Klassen).
        if (!type.IsStaticClass && type.Methods.All(m => !m.IsConstructor))
        {
            var access = type.Flags.HasFlag(TypeFlags.Public)
                ? MemberFlags.Public
                : MemberFlags.Internal;
            var ctor = new MethodSymbol(".ctor", _voidType, access, type, new BlockSyntax());
            type.Methods.Add(ctor);
            _allBodies.Add(ctor);
        }
    }

    private void ValidateClassModifiers(TypeSymbol type, ClassDeclarationSyntax decl)
    {
        bool hasStatic = type.IsStaticClass;
        if (hasStatic)
        {
            if (decl.BaseName != null)
                _diag.Add(DiagnosticSeverity.Error, "HX2008",
                    $"Die statische Klasse '{type.FullName}' kann keine Basisklasse haben.", decl.Span);
        }
        if (hasStatic && (type.IsAbstractClass || type.IsSealedClass))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2009",
                $"Die statische Klasse '{type.FullName}' kann nicht zusätzlich abstract oder sealed sein.", decl.Span);
        }
    }

    private void DeclareFields(TypeSymbol type, FieldDeclarationSyntax decl, string ns, List<string> usings)
    {
        var flags = MemberFlagsFromSyntax(decl.Modifiers, isField: true);

        // const impliziert static und erfordert einen Literal-Initialisierer.
        if (flags.HasFlag(MemberFlags.Const))
        {
            flags |= MemberFlags.Static;
            if (flags.HasFlag(MemberFlags.ReadOnly))
                _diag.Add(DiagnosticSeverity.Error, "HX2010",
                    $"Ein Feld kann nicht gleichzeitig 'const' und 'readonly' sein.", decl.Span);
        }

        var fieldType = ResolveTypeSyntax(decl.Type, ns, usings, decl.Span);
        if (fieldType is null) return;

        if (flags.HasFlag(MemberFlags.Const) &&
            fieldType.Primitive is not (HelixPrimitiveKind.Int or HelixPrimitiveKind.Bool or HelixPrimitiveKind.String))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2011",
                $"const-Felder müssen vom Typ int, bool oder string sein.", decl.Span);
        }

        if (fieldType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2012",
                $"Felder können nicht vom Typ 'void' sein.", decl.Span);
        }

        foreach (var declarator in decl.Declarators)
        {
            if (type.Fields.Any(f => f.Name == declarator.Name) || type.Properties.Any(p => p.Name == declarator.Name))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2013",
                    $"Der Member '{declarator.Name}' ist in '{type.FullName}' bereits deklariert.", declarator.Span);
                continue;
            }

            var field = new FieldSymbol(declarator.Name, fieldType, flags, type);

            // Initialisierer: Literale oder "new T[n]" (bewusste v1-Einschränkung).
            if (declarator.Initializer != null)
            {
                if (declarator.Initializer is LiteralExpressionSyntax literal)
                {
                    if (flags.HasFlag(MemberFlags.Const))
                    {
                        field.ConstValue = literal.Kind switch
                        {
                            LiteralKind.Int => literal.IntValue,
                            LiteralKind.String => literal.StringValue,
                            LiteralKind.True => true,
                            LiteralKind.False => false,
                            _ => null,
                        };
                        if (field.ConstValue is null)
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2014",
                                $"const-Felder brauchen einen Literal-Wert (int, bool oder string).", declarator.Span);
                        }
                    }
                    else if (field.IsStatic)
                    {
                        _staticInitializers.Add((field, declarator.Initializer));
                    }
                    else
                    {
                        _instanceInitializers.Add((field, declarator.Initializer));
                    }
                }
                else if (declarator.Initializer is ArrayCreationExpressionSyntax arrayCreation
                         && arrayCreation.Size != null && arrayCreation.Initializer == null
                         && !flags.HasFlag(MemberFlags.Const))
                {
                    // "private object[] daten = new object[4];" – wird im
                    // Konstruktor (bzw. statischen Konstruktor) ausgeführt.
                    if (field.IsStatic) _staticInitializers.Add((field, declarator.Initializer));
                    else _instanceInitializers.Add((field, declarator.Initializer));
                }
                else
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2015",
                        $"Feld-Initialisierer müssen Literale oder 'new T[größe]' sein.", declarator.Span);
                }
            }

            type.Fields.Add(field);
        }
    }

    private void DeclareMethod(TypeSymbol type, MethodDeclarationSyntax decl, string ns, List<string> usings)
    {
        var flags = MemberFlagsFromSyntax(decl.Modifiers, isField: false);
        var returnType = ResolveTypeSyntax(decl.ReturnType, ns, usings, decl.Span);
        if (returnType is null) return;

        var method = new MethodSymbol(decl.Name, returnType, flags, type, decl.Body);

        if (!BindParameters(method, decl.Parameters, ns, usings, decl.Span)) return;
        ValidateMethodModifiers(type, method, decl.Span, hasBody: decl.Body != null);

        if (type.Methods.Any(m => m.Name == decl.Name && m.ParamTypeRefs.SequenceEqual(method.ParamTypeRefs)))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2016",
                $"Die Methode '{type.FullName}::{decl.Name}' mit dieser Signatur existiert bereits.", decl.Span);
            return;
        }

        type.Methods.Add(method);
        _allBodies.Add(method);
    }

    private void DeclareConstructor(TypeSymbol type, ConstructorDeclarationSyntax decl, string ns, List<string> usings)
    {
        var flags = MemberFlagsFromSyntax(decl.Modifiers, isField: false);
        if (flags.HasFlag(MemberFlags.Static))
        {
            // Statischer Konstruktor: Name-Konvention ".cctor".
            if (decl.Parameters.Count != 0)
                _diag.Add(DiagnosticSeverity.Error, "HX2017",
                    "Ein statischer Konstruktor darf keine Parameter haben.", decl.Span);
            if (decl.BaseArguments != null)
                _diag.Add(DiagnosticSeverity.Error, "HX2018",
                    "Ein statischer Konstruktor kann kein ': base(...)' haben.", decl.Span);

            if (type.Methods.Any(m => m.IsStaticConstructor))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2019",
                    $"'{type.FullName}' hat bereits einen statischen Konstruktor.", decl.Span);
                return;
            }
            var cctor = new MethodSymbol(".cctor", _voidType, MemberFlags.Static | MemberFlags.Private, type, decl.Body);
            type.Methods.Add(cctor);
            _allBodies.Add(cctor);
            return;
        }

        if (type.IsStaticClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2020",
                $"Statische Klassen können keine Instanz-Konstruktoren haben.", decl.Span);
        }

        var ctor = new MethodSymbol(".ctor", _voidType, flags, type, decl.Body)
        {
            BaseArguments = decl.BaseArguments,
        };
        if (!BindParameters(ctor, decl.Parameters, ns, usings, decl.Span)) return;
        ValidateMethodModifiers(type, ctor, decl.Span, hasBody: true);

        if (type.Methods.Any(m => m.IsConstructor && m.ParamTypeRefs.SequenceEqual(ctor.ParamTypeRefs)))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2021",
                $"Ein Konstruktor mit dieser Signatur existiert in '{type.FullName}' bereits.", decl.Span);
            return;
        }

        type.Methods.Add(ctor);
        _allBodies.Add(ctor);
    }

    private void DeclareProperty(TypeSymbol type, PropertyDeclarationSyntax decl, string ns, List<string> usings)
    {
        var flags = MemberFlagsFromSyntax(decl.Modifiers, isField: false);
        var propType = ResolveTypeSyntax(decl.Type, ns, usings, decl.Span);
        if (propType is null) return;

        bool isIndexer = decl.Name == "this";
        TypeSymbol? indexType = null;

        if (isIndexer)
        {
            if (decl.IndexParameters.Count != 1)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2022",
                    "Ein Indexer braucht genau einen Index-Parameter.", decl.Span);
                return;
            }
            indexType = ResolveTypeSyntax(decl.IndexParameters[0].Type, ns, usings, decl.Span);
            if (indexType is null) return;
        }
        else if (decl.IndexParameters.Count > 0)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2023",
                $"Die Property '{decl.Name}' darf keine Parameter haben (Indexer mit 'this[...]').", decl.Span);
        }

        // Name gegenüber Feldern/Properties/Methoden eindeutig halten.
        if (type.Fields.Any(f => f.Name == decl.Name) || type.Properties.Any(p => p.Name == decl.Name) ||
            (!isIndexer && type.Methods.Any(m => m.Name == decl.Name)))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2024",
                $"Der Member '{decl.Name}' ist in '{type.FullName}' bereits deklariert.", decl.Span);
            return;
        }

        var prop = new PropertySymbol(isIndexer ? "Item" : decl.Name, propType, flags, type, isIndexer, indexType);

        bool hasGet = false, hasSet = false;
        bool isExternProperty = flags.HasFlag(MemberFlags.Extern);
        // Ein get-only Auto-Property bekommt ein readonly Backing-Field:
        // Schreibzugriffe sind dann nur im Konstruktor erlaubt.
        bool isGetOnly = decl.Accessors.Any(a => a.Kind == HelixTokenKind.GetKw)
                         && !decl.Accessors.Any(a => a.Kind == HelixTokenKind.SetKw);
        bool needsBackingField = !isExternProperty && !isIndexer
                                 && decl.Accessors.Any(a => a.Body == null);

        // Backing-Field für Auto-Properties zuerst erzeugen, damit die
        // synthetisierten Accessor-Rümpfe darauf zugreifen können.
        // (Die Slots vergeben wir gesammelt in DeclareMembersOfType.)
        FieldSymbol? backingField = null;
        if (needsBackingField)
        {
            var backingFlags = MemberFlags.Private | (flags.HasFlag(MemberFlags.Static) ? MemberFlags.Static : 0);
            if (isGetOnly) backingFlags |= MemberFlags.ReadOnly;
            backingField = new FieldSymbol("<" + prop.Name + ">k__BackingField", propType, backingFlags, type)
            {
                IsBackingField = true,
            };
            type.Fields.Add(backingField);
            prop.BackingField = backingField;
        }

        foreach (var accessor in decl.Accessors)
        {
            bool isGet = accessor.Kind == HelixTokenKind.GetKw;
            if (isGet ? hasGet : hasSet)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2025",
                    $"Doppelter {(isGet ? "get" : "set")}-Accessor in Property '{decl.Name}'.", accessor.Span);
                continue;
            }
            if (isGet) hasGet = true; else hasSet = true;

            var accFlags = flags | AccessorFlagsFromSyntax(accessor.Modifiers);
            string name = isGet ? prop.GetterName : prop.SetterName;

            // Auto-Accessor: Rumpf synthetisieren (liest/schreibt das Backing-Field).
            BlockSyntax? body = accessor.Body;
            if (body == null && backingField != null)
            {
                body = SynthesizeAccessorBody(isGet, backingField, decl.Span);
            }

            var method = new MethodSymbol(name, isGet ? propType : _voidType, accFlags, type, body);

            int paramSlot = method.IsStatic ? 0 : 1; // Instanz: this belegt Slot 0
            if (!isGet)
            {
                // Setter-Parameter: bei Indexern erst der Index, dann "value".
                if (isIndexer) { method.Parameters.Add(new ParameterSymbol("index", indexType!) { Slot = paramSlot++ }); }
                method.Parameters.Add(new ParameterSymbol("value", propType) { Slot = paramSlot });
            }
            else if (isIndexer)
            {
                method.Parameters.Add(new ParameterSymbol("index", indexType!) { Slot = paramSlot });
            }
            method.TotalLocalSlots = paramSlot + 1;

            if (isGet) prop.Getter = method; else prop.Setter = method;
            // Accessoren sind echte Methoden der Klasse (der Emitter und die
            // VM finden sie nur über type.Methods!).
            type.Methods.Add(method);
            _allBodies.Add(method);
        }

        if (!hasGet && !hasSet)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2026",
                $"Die Property '{decl.Name}' braucht mindestens einen Accessor (get/set).", decl.Span);
            return;
        }

        type.Properties.Add(prop);
    }

    /// <summary>Erzeugt den Rumpf für einen Auto-Accessor ("{ get; set; }").</summary>
    private BlockSyntax SynthesizeAccessorBody(bool isGet, FieldSymbol backingField, SourceSpan span)
    {
        var block = new BlockSyntax { Span = span };
        if (isGet)
        {
            var returnStmt = new ReturnStatementSyntax(
                new IdentifierExpressionSyntax(backingField.Name, span), span);
            block.Statements.Add(returnStmt);
        }
        else
        {
            var assignment = new AssignmentExpressionSyntax(
                AssignmentOperatorKind.Assign,
                new IdentifierExpressionSyntax(backingField.Name, span),
                new IdentifierExpressionSyntax("value", span),
                span);
            block.Statements.Add(new ExpressionStatementSyntax(assignment, span));
        }
        return block;
    }

    // ==================================================================
    // Phase 5: Modifier-Prüfungen und Override-Regeln
    // ==================================================================

    private void ValidateMethodModifiers(TypeSymbol type, MethodSymbol method, SourceSpan span, bool hasBody)
    {
        var flags = method.Flags;

        if (flags.HasFlag(MemberFlags.Static) &&
            (flags.HasFlag(MemberFlags.Virtual) || flags.HasFlag(MemberFlags.Override) || flags.HasFlag(MemberFlags.Abstract)))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2027",
                $"Statische Methoden können nicht virtual, override oder abstract sein.", span);
        }
        if (flags.HasFlag(MemberFlags.Abstract) && !type.IsAbstractClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2028",
                $"Abstrakte Member sind nur in abstrakten Klassen erlaubt ('{type.FullName}' ist nicht abstract).", span);
        }
        if (flags.HasFlag(MemberFlags.Abstract) && flags.HasFlag(MemberFlags.Sealed))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2029",
                "Ein Member kann nicht gleichzeitig abstract und sealed sein.", span);
        }
        if (flags.HasFlag(MemberFlags.Sealed) && !flags.HasFlag(MemberFlags.Override))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2030",
                "'sealed' ist nur zusammen mit 'override' erlaubt.", span);
        }
        if (flags.HasFlag(MemberFlags.Override) && flags.HasFlag(MemberFlags.Virtual))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2031",
                "Ein Member kann nicht gleichzeitig virtual und override sein.", span);
        }
        if (flags.HasFlag(MemberFlags.Extern))
        {
            if (flags.HasFlag(MemberFlags.Abstract))
                _diag.Add(DiagnosticSeverity.Error, "HX2032",
                    "Ein Member kann nicht gleichzeitig extern und abstract sein.", span);
            if (hasBody)
                _diag.Add(DiagnosticSeverity.Error, "HX2033",
                    "Externe (extern) Methoden haben keinen Rumpf – nur ';' nach der Signatur.", span);
        }
        else if (!flags.HasFlag(MemberFlags.Abstract) && !hasBody)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2034",
                $"'{method.Name}' braucht einen Rumpf oder die Modifier abstract/extern.", span);
        }

        if (type.IsStaticClass && !method.IsStatic && !method.IsConstructor)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2035",
                $"In der statischen Klasse '{type.FullName}' müssen alle Member static sein.", span);
        }
    }

    private void ValidateOverrides()
    {
        foreach (var type in _internalTypes)
        {
            foreach (var method in type.Methods)
            {
                // Konstruktoren nehmen an der Überschattungsprüfung nicht teil
                // (alle Klassen haben ".ctor" – Vererbung ist dort kein Konflikt).
                if (method.IsConstructor || method.IsStaticConstructor) continue;

                // Methoden, die einen Basisklassen-Member gleichen Namens+Signatur überschatten.
                var baseCandidate = FindInBaseChain(type.BaseType, method.Name, method.ParamTypeRefs);
                if (baseCandidate != null)
                {
                    bool baseIsVirtual = baseCandidate.IsVirtual || baseCandidate.IsAbstract;
                    if (method.IsOverride)
                    {
                        if (!baseIsVirtual)
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2036",
                                $"'{method}' kann nicht überschrieben werden: Die Basismethode ist nicht virtual.", SourceSpan.None);
                        }
                    }
                    else if (method.IsStatic == baseCandidate.IsStatic)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2037",
                            $"'{method}' überschattet '{baseCandidate}' – überschreiben mit 'override' ist hier Pflicht.",
                            SourceSpan.None);
                    }
                }
            }
        }
    }

    private static MethodSymbol? FindInBaseChain(TypeSymbol? baseType, string name, List<string> paramRefs)
    {
        for (TypeSymbol? t = baseType; t != null; t = t.BaseType)
        {
            foreach (var m in t.Methods)
            {
                if (m.Name == name && m.ParamTypeRefs.SequenceEqual(paramRefs)) return m;
            }
        }
        return null;
    }

    // ==================================================================
    // Phase 6: Methodenrüpfe binden
    // ==================================================================

    private void BindBodies()
    {
        // Statische Feld-Initialisierer: .cctor sicherstellen und Werte anhängen.
        if (_staticInitializers.Count > 0)
        {
            foreach (var type in _internalTypes)
            {
                var ownStatics = _staticInitializers.Where(e => e.Field.Owner == type && e.Field.IsStatic).ToList();
                if (ownStatics.Count == 0) continue;

                var cctor = type.Methods.FirstOrDefault(m => m.IsStaticConstructor);
                if (cctor is null)
                {
                    cctor = new MethodSymbol(".cctor", _voidType, MemberFlags.Static | MemberFlags.Private, type, new BlockSyntax());
                    type.Methods.Add(cctor);
                    _allBodies.Add(cctor);
                }
                foreach (var (field, value) in ownStatics)
                {
                    cctor.StaticInitializers.Add((field, value));
                }
            }
        }

        // Instanz-Feld-Initialisierer: an alle Konstruktoren der Klasse anhängen.
        if (_instanceInitializers.Count > 0)
        {
            foreach (var type in _internalTypes)
            {
                var ownInits = _instanceInitializers.Where(e => e.Field.Owner == type && !e.Field.IsStatic).ToList();
                if (ownInits.Count == 0) continue;

                foreach (var ctor in type.Methods.Where(m => m.IsConstructor))
                {
                    foreach (var (field, value) in ownInits)
                    {
                        ctor.InstanceInitializers.Add((field, value));
                    }
                }
            }
        }

        foreach (var type in _internalTypes)
        {
            foreach (var method in type.Methods)
            {
                if (method.Body is null) continue;
                BindMethodBody(type, method);
            }
        }
    }

    private void BindMethodBody(TypeSymbol type, MethodSymbol method)
    {
        var ctx = new BindingContext
        {
            CurrentType = type,
            CurrentMethod = method,
        };
        var (fileNs, fileUsings) = GetFileScope(type);
        ctx.NamespaceChain.Add(fileNs);
        ctx.Usings.AddRange(fileUsings);

        // Slots vergeben: bei Instanzmethoden ist this Slot 0.
        int nextSlot = 0;
        if (!method.IsStatic) nextSlot = 1; // this
        foreach (var param in method.Parameters)
        {
            param.Slot = nextSlot++;
            ctx.DeclareLocal(new LocalSymbol(param.Name, param.Type, param.Slot));
        }

        // Setter bekommen den impliziten "value"-Parameter (in DeclareProperty angelegt).

        ctx.NextSlot = nextSlot;
        var expressionBinder = new ExpressionBinder(this, _diag);

        // Bei Konstruktoren: den Basisklassen-Konstruktor auflösen und die
        // ": base(...)"-Argumente binden (sie dürfen Parameter nutzen).
        if (method.IsConstructor && !method.IsStaticConstructor)
        {
            ResolveBaseConstructor(type, method, ctx, expressionBinder);
            // Instanz-Feld-Initialisierer im Konstruktor-Kontext binden.
            foreach (var (_, value) in method.InstanceInitializers)
            {
                expressionBinder.BindExpression(value, ctx);
            }
        }
        else if (method.IsStaticConstructor)
        {
            // Statische Feld-Initialisierer im .cctor-Kontext binden.
            foreach (var (_, value) in method.StaticInitializers)
            {
                expressionBinder.BindExpression(value, ctx);
            }
        }

        expressionBinder.BindStatement(method.Body!, ctx);
        method.TotalLocalSlots = ctx.NextSlot;

        // "Nicht alle Codepfade geben einen Wert zurück": Nicht-void-Methoden
        // müssen auf jedem Pfad enden (return/throw/endlose Schleife).
        if (!method.IsConstructor && !method.IsStaticConstructor
            && method.ReturnType.Primitive != HelixPrimitiveKind.Void
            && !AlwaysExits(method.Body))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2128",
                "Nicht alle Codepfade geben einen Wert zurück.", method.Body.Span);
        }
    }

    /// <summary>
    /// Liefert true, wenn die Anweisung garantiert nie "am Ende durchfällt":
    /// return, throw, ein Block mit solcher Anweisung, ein if mit beiden
    /// Zweigen, eine endlose Schleife ohne break oder ein try, bei dem Rumpf
    /// und alle Handler garantiert weiterlaufen.
    /// </summary>
    private static bool AlwaysExits(StatementSyntax statement)
    {
        switch (statement)
        {
            case ReturnStatementSyntax:
            case ThrowStatementSyntax:
                return true;

            case BlockSyntax block:
                return block.Statements.Any(AlwaysExits);

            case IfStatementSyntax ifStmt:
                return ifStmt.Else != null && AlwaysExits(ifStmt.Then) && AlwaysExits(ifStmt.Else);

            case WhileStatementSyntax whileStmt:
                return IsConstantTrue(whileStmt.Condition) && !ContainsBreak(whileStmt.Body);

            case ForStatementSyntax forStmt:
                return (forStmt.Condition == null || IsConstantTrue(forStmt.Condition))
                       && !ContainsBreak(forStmt.Body);

            case TryStatementSyntax tryStmt:
                return AlwaysExits(tryStmt.Body) && tryStmt.Catches.All(c => AlwaysExits(c.Body));

            default:
                return false;
        }
    }

    private static bool IsConstantTrue(ExpressionSyntax expression)
        => expression is LiteralExpressionSyntax literal && literal.Kind == LiteralKind.True;

    /// <summary>
    /// Sucht ein break auf DIESER Schleifenebene: Blöcke, if und try werden
    /// durchsucht, verschachtelte Schleifen nicht (deren break gehört ihnen).
    /// </summary>
    private static bool ContainsBreak(StatementSyntax statement)
    {
        switch (statement)
        {
            case BreakStatementSyntax:
                return true;
            case BlockSyntax block:
                return block.Statements.Any(ContainsBreak);
            case IfStatementSyntax ifStmt:
                return ContainsBreak(ifStmt.Then) || (ifStmt.Else != null && ContainsBreak(ifStmt.Else));
            case TryStatementSyntax tryStmt:
                return ContainsBreak(tryStmt.Body) || tryStmt.Catches.Any(c => ContainsBreak(c.Body));
            default:
                return false; // Schleifen nicht durchsteigen
        }
    }

    /// <summary>
    /// Sucht den passenden Basisklassen-Konstruktor (explizit per ": base(...)"
    /// oder implizit den parameterlosen) und speichert ihn in der Methode.
    /// </summary>
    private void ResolveBaseConstructor(TypeSymbol type, MethodSymbol method, BindingContext ctx, ExpressionBinder expressionBinder)
    {
        if (type.BaseType is null)
        {
            method.ResolvedBaseCtor = null; // Wurzeltyp (z. B. System.Object selbst)
            return;
        }

        if (method.BaseArguments != null)
        {
            var argTypes = method.BaseArguments.Select(a => expressionBinder.BindExpression(a, ctx)).ToList();
            var ctors = type.BaseType.Methods.Where(m => m.IsConstructor).ToList();
            var chosen = expressionBinder.ResolveMethodOverload(ctors, argTypes, method.Body!.Span, type.BaseType.FullName);
            if (chosen is null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2043",
                    $"Kein Konstruktor von '{type.BaseType.FullName}' passt zu den ': base(...)'-Argumenten.", method.Body.Span);
            }
            method.ResolvedBaseCtor = chosen;
            return;
        }

        var parameterless = type.BaseType.Methods.FirstOrDefault(m => m.IsConstructor && m.Parameters.Count == 0);
        if (parameterless is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2044",
                $"Die Basisklasse '{type.BaseType.FullName}' hat keinen parameterlosen Konstruktor – bitte ': base(...)' angeben.",
                method.Body!.Span);
        }
        method.ResolvedBaseCtor = parameterless;
    }

    private (string Namespace, List<string> Usings) GetFileScope(TypeSymbol type)
    {
        var decl = type.Declaration!;
        return _classFile[decl];
    }

    /// <summary>Datei-Scope (Namespace + usings) für den ExpressionBinder.</summary>
    public (string Namespace, List<string> Usings) GetFileScopeForContext(BindingContext ctx)
        => GetFileScope(ctx.CurrentType);

    // ==================================================================
    // Phase 7: Einstiegspunkt
    // ==================================================================

    private void FindEntryPoint()
    {
        var candidates = new List<MethodSymbol>();
        foreach (var type in _internalTypes)
        {
            foreach (var method in type.Methods)
            {
                if (method.Name != "Main" || !method.IsStatic) continue;
                if (method.ReturnType.Primitive is not (HelixPrimitiveKind.Void or HelixPrimitiveKind.Int)) continue;
                if (method.Parameters.Count == 0) { candidates.Add(method); continue; }
                if (method.Parameters.Count == 1 && method.Parameters[0].Type.FullName == "string[]") candidates.Add(method);
            }
        }

        if (candidates.Count == 1) EntryPoint = candidates[0];
        else if (candidates.Count > 1)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2040",
                $"Mehrere gültige Einstiegspunkte gefunden – es muss genau eine statische Main-Methode geben.",
                SourceSpan.None);
        }
    }

    // ==================================================================
    // Namens- und Typauflösung
    // ==================================================================

    /// <summary>Löst einen geschriebenen Namen im Kontext von Namespace/usings auf.</summary>
    public TypeSymbol? ResolveWrittenName(string written, string ns, List<string> usings)
    {
        var direct = TryResolveTypeName(written);
        if (direct != null && (!written.Contains('.') || true)) return direct;

        // Einfacher Name: im Namespace-Aufwärtsweg suchen.
        if (!written.Contains('.'))
        {
            var parts = ns.Length == 0 ? Array.Empty<string>() : ns.Split('.');
            for (int i = parts.Length; i >= 0; i--)
            {
                string candidate = i == 0 ? written : string.Join(".", parts.Take(i)) + "." + written;
                if (_internalByName.TryGetValue(candidate, out var t)) return t;
                if (_externalByName.TryGetValue(candidate, out var e)) return e;
            }
            foreach (string u in usings)
            {
                string candidate = u + "." + written;
                if (_internalByName.TryGetValue(candidate, out var t)) return t;
                if (_externalByName.TryGetValue(candidate, out var e)) return e;
            }
        }
        return null;
    }

    /// <summary>Löst eine geschriebene Typangabe auf (für den ExpressionBinder öffentlich).</summary>
    public TypeSymbol? ResolveTypeSyntax(TypeSyntax type, string ns, List<string> usings, SourceSpan span)
    {
        string written = type.Name + (type.IsArray ? "[]" : "");
        var resolved = ResolveWrittenName(written, ns, usings);
        if (resolved is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2041",
                $"Der Typ '{written}' wurde nicht gefunden.", span);
        }
        return resolved;
    }

    // ==================================================================
    // Hilfsfunktionen für Modifier
    // ==================================================================

    private static MemberFlags MemberFlagsFromSyntax(List<HelixToken> modifiers, bool isField)
    {
        var flags = MemberFlags.None;
        var access = MemberFlags.None;
        foreach (var mod in modifiers)
        {
            switch (mod.Kind)
            {
                // Zugriffsmodifikator: der letzte gewinnt (Mischformen wie
                // "protected internal" unterstützt v1 bewusst nicht).
                case HelixTokenKind.PublicKw: access = MemberFlags.Public; break;
                case HelixTokenKind.PrivateKw: access = MemberFlags.Private; break;
                case HelixTokenKind.InternalKw: access = MemberFlags.Internal; break;
                case HelixTokenKind.ProtectedKw: access = MemberFlags.Protected; break;

                case HelixTokenKind.StaticKw: flags |= MemberFlags.Static; break;
                case HelixTokenKind.VirtualKw: flags |= MemberFlags.Virtual; break;
                case HelixTokenKind.OverrideKw: flags |= MemberFlags.Override; break;
                case HelixTokenKind.AbstractKw: flags |= MemberFlags.Abstract; break;
                case HelixTokenKind.SealedKw: flags |= MemberFlags.Sealed; break;
                case HelixTokenKind.ReadOnlyKw: flags |= MemberFlags.ReadOnly; break;
                case HelixTokenKind.ConstKw: flags |= MemberFlags.Const; break;
                case HelixTokenKind.ExternKw: flags |= MemberFlags.Extern; break;
            }
        }
        // C#-Standard für Klassen-Member: private.
        if (access == MemberFlags.None) access = MemberFlags.Private;
        return flags | access;
    }

    private static MemberFlags AccessorFlagsFromSyntax(List<HelixToken> modifiers)
    {
        foreach (var mod in modifiers)
        {
            if (mod.Kind == HelixTokenKind.PrivateKw) return MemberFlags.Private;
        }
        return 0;
    }

    private bool BindParameters(MethodSymbol method, List<ParameterSyntax> parameters, string ns, List<string> usings, SourceSpan span)
    {
        foreach (var paramSyntax in parameters)
        {
            var paramType = ResolveTypeSyntax(paramSyntax.Type, ns, usings, paramSyntax.Span);
            if (paramType is null) return false;
            if (paramType.Primitive == HelixPrimitiveKind.Void)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2042",
                    $"Parameter können nicht vom Typ 'void' sein.", paramSyntax.Span);
                return false;
            }
            method.Parameters.Add(new ParameterSymbol(paramSyntax.Name, paramType));
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Sammelbehälter (als Felder, damit DeclareMembers und BindBodies sie teilen)
    // ------------------------------------------------------------------
    private readonly List<MethodSymbol> _allBodies = new();
    private readonly List<(FieldSymbol Field, ExpressionSyntax Value)> _staticInitializers = new();
    private readonly List<(FieldSymbol Field, ExpressionSyntax Value)> _instanceInitializers = new();
}
