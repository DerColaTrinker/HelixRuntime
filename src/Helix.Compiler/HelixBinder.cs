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

    // Generische Definitionen (Basisname ohne Typparameter -> Definition).
    private readonly Dictionary<string, TypeSymbol> _genericDefinitions = new(StringComparer.Ordinal);
    // Bereits erzeugte generische Instanzen (vollständiger Name -> Instanz).
    private readonly Dictionary<string, TypeSymbol> _genericInstances = new(StringComparer.Ordinal);

    /// <summary>Alle erzeugten INTERNEN generischen Instanzen (für die Emission).</summary>
    public IReadOnlyList<TypeSymbol> GenericInstances
        => _genericInstances.Values.Where(i => !i.GenericDefinition?.IsExternal == true).ToList();

    // Für jede Klasse: ihr Namespace und die usings ihrer Datei.
    private readonly Dictionary<ClassDeclarationSyntax, (string Namespace, List<string> Usings)> _classFile = new();

    // Primitive (je Binder-Instanz einmalig erzeugt):
    private readonly TypeSymbol _intType;
    private readonly TypeSymbol _longType;
    private readonly TypeSymbol _floatType;
    private readonly TypeSymbol _byteType;
    private readonly TypeSymbol _doubleType;
    private readonly TypeSymbol _charType;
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
    public TypeSymbol LongType => _longType;
    public TypeSymbol FloatType => _floatType;
    public TypeSymbol ByteType => _byteType;
    public TypeSymbol DoubleType => _doubleType;
    public TypeSymbol CharType => _charType;
    public TypeSymbol BoolType => _boolType;
    public TypeSymbol StringType => _stringType;
    public TypeSymbol ObjectType => _objectType;
    public TypeSymbol VoidType => _voidType;

    private readonly bool _testMode;

    public HelixBinder(List<CompilationUnitSyntax> units, List<ArchiveReader> references, DiagnosticBag diagnostics)
        : this(units, references, diagnostics, testMode: false)
    {
    }

    public HelixBinder(List<CompilationUnitSyntax> units, List<ArchiveReader> references, DiagnosticBag diagnostics, bool testMode)
    {
        // Generische Instanzen sind pro Kompilierung gültig.
        TypeSymbol.ResetInstanceCache();
        _testMode = testMode;
        _units = units;
        _references = references;
        _diag = diagnostics;

        _intType = TypeSymbol.CreatePrimitive("int", HelixPrimitiveKind.Int);
        _longType = TypeSymbol.CreatePrimitive("long", HelixPrimitiveKind.Long);
        _floatType = TypeSymbol.CreatePrimitive("float", HelixPrimitiveKind.Float);
        _byteType = TypeSymbol.CreatePrimitive("byte", HelixPrimitiveKind.Byte);
        _doubleType = TypeSymbol.CreatePrimitive("double", HelixPrimitiveKind.Double);
        _charType = TypeSymbol.CreatePrimitive("char", HelixPrimitiveKind.Char);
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

        ResolveInterfaceMembers();
        ResolveBaseTypes();
        ImportExternalMembers();
        DeclareMembers();
        // Generische Instanzen, die während der Deklaration als Shell
        // entstanden sind (z. B. Feldtyp in früher deklarierter Klasse),
        // bekommen jetzt ihre Member.
        TypeSymbol.FillPendingInstances();

        // out/ref-Desugaring nachziehen: Parameter-Typen wurden während der
        // Deklarationsphase gebunden — damals war die OutRef<T>-Box aus einer
        // externen Bibliothek noch eine leere Instanz-Shell (ImportExternal-
        // Members lief erst danach), ihr Value-Feld war also nicht auflösbar.
        // Jetzt sind die Felder da — das Rewriting der Body-Zugriffe (im
        // Binden der Rümpfe) braucht das Feld.
        foreach (var type in _internalTypes)
        {
            foreach (var method in type.Methods)
            {
                foreach (var param in method.Parameters)
                {
                    if (param.IsOutRef && param.OutRefValueField is null)
                    {
                        param.OutRefValueField = param.Type.Fields.FirstOrDefault(f => f.Name == "value");
                    }
                }
            }
        }
        ValidateOverrides();
        GenerateStructEquality();
        BindBodies();
        FindEntryPoint();

        if (_testMode)
        {
            GenerateTestRunner();
        }
        else
        {
            StripTestMembers();
        }
    }

    /// <summary>
    /// Spezielle Methoden (Konstruktoren, Accessoren, Operatoren, versteckte
    /// Lambda-Methoden) sind keine Test-Methoden — auch nicht in test-Klassen.
    /// </summary>
    private static bool IsSpecialMethod(MethodSymbol method)
    {
        if (method.IsConstructor || method.IsStaticConstructor) return true;
        if (method.Name.StartsWith("get_") || method.Name.StartsWith("set_")) return true;
        if (method.Name.StartsWith("op_")) return true;
        if (method.Name.StartsWith("<Lambda>")) return true;
        return false;
    }

    /// <summary>true, wenn das Attribut mit dem Namen vorhanden ist.</summary>
    private static bool HasAttribute(List<Helix.Common.AttributeEntry> attributes, string name)
        => attributes.Any(a => a.Name == name);

    /// <summary>Variante für Deklarations-Syntax (Typparameter noch nicht konvertiert).</summary>
    private static bool HasSyntaxAttribute(List<AttributeSyntax> attributes, string name)
        => attributes.Any(a => a.Name == name);

    /// <summary>
    /// Normal-Build: test-Methoden und test-Klassen werden aus dem Archiv
    /// entfernt — Testcode gehört nicht in eine ausgelieferte Anwendung.
    /// </summary>
    private void StripTestMembers()
    {
        foreach (var type in _internalTypes.ToList())
        {
            if (type.Flags.HasFlag(TypeFlags.Test) || type.FullName.StartsWith("__Mock_")
                || type.FullName.StartsWith("__Delegate_"))
            {
                _internalTypes.Remove(type);
                _internalByName.Remove(type.FullName);
                continue;
            }
            type.Methods.RemoveAll(m => m.Flags.HasFlag(MemberFlags.Test));
        }
    }

    /// <summary>
    /// Test-Modus: sammelt alle test-Methoden (Modifikator) bzw. alle
    /// Methoden test-Klassen und erzeugt eine synthetische Klasse mit Main,
    /// die jeden Test über die TestRunner-Bibliothek ausführt. Der
    /// Rückgabewert (Anzahl Fehlschläge) wird zum Exit-Code.
    /// </summary>
    private void GenerateTestRunner()
    {
        var tests = new List<(TypeSymbol Owner, MethodSymbol Method)>();
        foreach (var type in _internalTypes)
        {
            bool testClass = type.Flags.HasFlag(TypeFlags.Test);
            foreach (var candidate in type.Methods)
            {
                bool istTest = candidate.Flags.HasFlag(MemberFlags.Test);
                if (!istTest && !testClass) continue;
                // In test-Klassen sind alle Methoden automatisch Tests —
                // aber keine Konstruktoren, Accessoren, Operatoren oder
                // versteckten Lambda-Methoden.
                if (testClass && !istTest && IsSpecialMethod(candidate)) continue;
                if (!candidate.IsStatic)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2161",
                        $"Die Test-Methode '{type.FullName}::{candidate.Name}' muss statisch sein.", candidate.Body?.Span ?? SourceSpan.None);
                    continue;
                }
                if (candidate.Parameters.Count != 0)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2162",
                        $"Die Test-Methode '{type.FullName}::{candidate.Name}' darf keine Parameter haben.", candidate.Body?.Span ?? SourceSpan.None);
                    continue;
                }
                if (candidate.ReturnType.Primitive != HelixPrimitiveKind.Void)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2168",
                        $"Die Test-Methode '{type.FullName}::{candidate.Name}' muss void zurückgeben.", candidate.Body?.Span ?? SourceSpan.None);
                    continue;
                }
                tests.Add((type, candidate));
            }
        }

        var classInfo = new ClassDeclarationSyntax { Name = "__TestRunner", Span = SourceSpan.None };

        // Pro Test: Name + Timeout (aus [Timeout(ms)], 0 = keiner) +
        // SkipOnOs-Ziel (aus [SkipOnOs("os")], leer = keiner).
        var entries = new List<(int Index, string Name, long Timeout, string SkipOs)>();
        var ignored = new List<(string Name, string Grund)>();
        int index = 0;
        foreach (var (owner, testMethod) in tests)
        {
            string name = owner.FullName + "::" + testMethod.Name;
            var isIgnored = testMethod.Attributes.FirstOrDefault(a => a.Name == "Ignore");
            if (isIgnored != null)
            {
                string reason = isIgnored.ValueAsText();
                if (reason.Length == 0) { reason = "ohne Angabe"; }
                ignored.Add((name, reason));
                continue;
            }
            var timeout = testMethod.Attributes.FirstOrDefault(a => a.Name == "Timeout");
            var skipOsAttribute = testMethod.Attributes.FirstOrDefault(a => a.Name == "SkipOnOs");
            entries.Add((index, name, timeout?.IntValue ?? 0, skipOsAttribute?.ValueAsText() ?? ""));
            index++;
        }

        // ---- Main(string[] args) mit drei Modi ---------------------------
        //   (keine args)  → alle Tests (TestRunner, wie bisher)
        //   args[0]="liste" → "TEST i name timeout"-Zeilen (für die CLI)
        //   args[0]=Index   → NUR diesen Test ausführen (RunN, Exit 0/1)
        var mainBody = new BlockSyntax { Span = SourceSpan.None };

        // if (args.Length > 0) { ... }
        var argsBlock = new BlockSyntax { Span = SourceSpan.None };

        // if (args[0] == "liste") { TEST-Zeilen; return 0; }
        var listBlock = new BlockSyntax { Span = SourceSpan.None };
        foreach (var (nr, name, timeout, skipOs) in entries)
        {
            if (skipOs.Length > 0)
            {
                // [SkipOnOs]: erst zur LAUFZEIT entscheiden — passt das
                // Betriebssystem, als IGNORED melden (die CLI zählt den Test
                // dann als übersprungen), sonst als normalen Test aufführen.
                listBlock.Statements.Add(new IfStatementSyntax(
                    OsVergleich(skipOs),
                    new BlockSyntax
                    {
                        Span = SourceSpan.None,
                        Statements = { WriteLineAnweisung("IGNORED " + name + " nicht kompatibel mit " + skipOs) },
                    },
                    new BlockSyntax
                    {
                        Span = SourceSpan.None,
                        Statements = { WriteLineAnweisung("TEST " + nr + " " + name + " " + timeout) },
                    },
                    SourceSpan.None));
            }
            else
            {
                listBlock.Statements.Add(WriteLineAnweisung("TEST " + nr + " " + name + " " + timeout));
            }
        }
        listBlock.Statements.Add(new ReturnStatementSyntax(
            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None), SourceSpan.None));

        var listIf = new IfStatementSyntax(
            new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                new ElementAccessExpressionSyntax(
                    new IdentifierExpressionSyntax("args", SourceSpan.None),
                    new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None),
                    SourceSpan.None),
                new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', "liste", SourceSpan.None),
                SourceSpan.None),
            listBlock, null, SourceSpan.None);
        argsBlock.Statements.Add(listIf);

        // Pro Test: if (args[0] == "i") { return RunI(); }
        foreach (var (nr, name, timeout, _) in entries)
        {
            var indexIf = new IfStatementSyntax(
                new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                    new ElementAccessExpressionSyntax(
                        new IdentifierExpressionSyntax("args", SourceSpan.None),
                        new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None),
                        SourceSpan.None),
                    new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', nr.ToString(), SourceSpan.None),
                    SourceSpan.None),
                new BlockSyntax
                {
                    Span = SourceSpan.None,
                    Statements =
                    {
                        new ReturnStatementSyntax(
                            new InvocationExpressionSyntax(
                                new IdentifierExpressionSyntax("Run" + nr, SourceSpan.None), SourceSpan.None),
                            SourceSpan.None),
                    },
                },
                null, SourceSpan.None);
            argsBlock.Statements.Add(indexIf);
        }

        // --filter <muster>: nur Tests, deren Name das Muster enthält.
        // Ein sinnvoller Filter läuft alle passenden Tests und meldet über
        // den Exit-Code, ob mindestens einer fehlgeschlagen ist.
        var filterIf = new IfStatementSyntax(
            new BinaryExpressionSyntax(BinaryOperatorKind.AndAnd,
                new BinaryExpressionSyntax(BinaryOperatorKind.Gt,
                    new MemberAccessExpressionSyntax(
                        new IdentifierExpressionSyntax("args", SourceSpan.None), "Length", SourceSpan.None),
                    new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", SourceSpan.None),
                    SourceSpan.None),
                new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                    new ElementAccessExpressionSyntax(
                        new IdentifierExpressionSyntax("args", SourceSpan.None),
                        new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None),
                        SourceSpan.None),
                    new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', "--filter", SourceSpan.None),
                    SourceSpan.None),
                SourceSpan.None),
            new BlockSyntax
            {
                Span = SourceSpan.None,
                Statements =
                {
                    new LocalDeclarationStatementSyntax(new TypeSyntax("string", false, SourceSpan.None), SourceSpan.None)
                    {
                        Declarators = { new VariableDeclaratorSyntax("muster",
                            new ElementAccessExpressionSyntax(
                                new IdentifierExpressionSyntax("args", SourceSpan.None),
                                new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", SourceSpan.None),
                                SourceSpan.None), SourceSpan.None) },
                    },
                    new LocalDeclarationStatementSyntax(new TypeSyntax("int", false, SourceSpan.None), SourceSpan.None)
                    {
                        Declarators = { new VariableDeclaratorSyntax("fehlgeschlagen",
                            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None), SourceSpan.None) },
                    },
                },
            }, null, SourceSpan.None);
        foreach (var (nr, name, timeout, _) in entries)
        {
            var enthaeltIf = new IfStatementSyntax(
                new InvocationExpressionSyntax(
                    new MemberAccessExpressionSyntax(
                        // Der Testname liegt als Literal vor — die 'name'-Lokale
                        // existiert erst im Nachfolge-Block (Normalmodus).
                        new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', name, SourceSpan.None),
                        "Contains", SourceSpan.None),
                    SourceSpan.None),
                new BlockSyntax
                {
                    Span = SourceSpan.None,
                    Statements =
                    {
                        new ExpressionStatementSyntax(new AssignmentExpressionSyntax(
                            AssignmentOperatorKind.Assign,
                            new IdentifierExpressionSyntax("fehlgeschlagen", SourceSpan.None),
                            new BinaryExpressionSyntax(BinaryOperatorKind.Add,
                                new IdentifierExpressionSyntax("fehlgeschlagen", SourceSpan.None),
                                new InvocationExpressionSyntax(
                                    new IdentifierExpressionSyntax("Run" + nr, SourceSpan.None), SourceSpan.None),
                                SourceSpan.None),
                            SourceSpan.None), SourceSpan.None),
                    },
                }, null, SourceSpan.None);
            ((InvocationExpressionSyntax)enthaeltIf.Condition).Arguments.Add(new IdentifierExpressionSyntax("muster", SourceSpan.None));
            ((BlockSyntax)filterIf.Then).Statements.Add(enthaeltIf);
        }
        ((BlockSyntax)filterIf.Then).Statements.Add(new IfStatementSyntax(
            new BinaryExpressionSyntax(BinaryOperatorKind.Gt,
                new IdentifierExpressionSyntax("fehlgeschlagen", SourceSpan.None),
                new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None),
                SourceSpan.None),
            new BlockSyntax { Span = SourceSpan.None, Statements = { new ReturnStatementSyntax(
                new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", SourceSpan.None), SourceSpan.None) } },
            null, SourceSpan.None));
        ((BlockSyntax)filterIf.Then).Statements.Add(new ReturnStatementSyntax(
            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None), SourceSpan.None));
        argsBlock.Statements.Add(filterIf);

        // Unbekannter Index: Exit 2.
        argsBlock.Statements.Add(new ReturnStatementSyntax(
            new LiteralExpressionSyntax(LiteralKind.Int, 2, 0, '\0', "", SourceSpan.None), SourceSpan.None));

        mainBody.Statements.Add(new IfStatementSyntax(
            new BinaryExpressionSyntax(BinaryOperatorKind.Gt,
                new MemberAccessExpressionSyntax(
                    new IdentifierExpressionSyntax("args", SourceSpan.None), "Length", SourceSpan.None),
                new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", SourceSpan.None),
                SourceSpan.None),
            argsBlock, null, SourceSpan.None));

        // ---- Normalmodus: alle Tests (bisheriges Verhalten) ---------------
        var runnerTyp = new TypeSyntax("System.UnitTest.TestRunner", false, SourceSpan.None);
        var runnerDecl = new LocalDeclarationStatementSyntax(runnerTyp, SourceSpan.None);
        runnerDecl.Declarators.Add(new VariableDeclaratorSyntax("runner",
            new NewObjectExpressionSyntax("System.UnitTest.TestRunner", SourceSpan.None), SourceSpan.None));
        mainBody.Statements.Add(runnerDecl);

        foreach (var (owner, testMethod) in tests)
        {
            string name = owner.FullName + "::" + testMethod.Name;
            var isIgnored = testMethod.Attributes.FirstOrDefault(a => a.Name == "Ignore");
            var skipOsAttribute = testMethod.Attributes.FirstOrDefault(a => a.Name == "SkipOnOs");
            string skipOs = skipOsAttribute != null ? skipOsAttribute.ValueAsText() : "";

            if (isIgnored != null)
            {
                // Ignore: sofort überspringen (Grund zur Compile-Zeit bekannt).
                string reason = isIgnored.ValueAsText();
                if (reason.Length == 0) { reason = "ohne Angabe"; }
                var skipCall = new InvocationExpressionSyntax(
                    new MemberAccessExpressionSyntax(
                        new IdentifierExpressionSyntax("runner", SourceSpan.None), "Skip", SourceSpan.None),
                    SourceSpan.None);
                skipCall.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', name, SourceSpan.None));
                skipCall.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', reason, SourceSpan.None));
                mainBody.Statements.Add(new ExpressionStatementSyntax(skipCall, SourceSpan.None));
                continue;
            }

            // [Repeat(n)]: eine Wrapper-Methode läuft den Test n-mal (Default 1)
            // — der Runner registered die Wrapper statt der Test-Methode.
            var span = SourceSpan.None;
            var repeatAttribute = testMethod.Attributes.FirstOrDefault(a => a.Name == "Repeat");
            int repeatCount = repeatAttribute != null ? (int)repeatAttribute.IntValue : 1;
            if (repeatCount < 1) { repeatCount = 1; }

            var registered = testMethod;
            if (repeatCount > 1)
            {
                // Eine Wrapper-Methode in der Owner-Klasse: läuft den Test
                // repeatCount-mal. Der Runner registered die Wrapper statt
                // des Tests — Repeat wirkt in beiden Modi (Runner + Einzellauf).
                var wrapperName = testMethod.Name + "_Wiederholt";
                var wrapperSpan = SourceSpan.None;
                var wrapperBlock = new BlockSyntax { Span = wrapperSpan };
                wrapperBlock.Statements.Add(new ForStatementSyntax(
                    new LocalDeclarationStatementSyntax(new TypeSyntax("int", false, wrapperSpan), wrapperSpan)
                    {
                        Declarators = { new VariableDeclaratorSyntax("iteration",
                            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", wrapperSpan), wrapperSpan) },
                    },
                    new BinaryExpressionSyntax(BinaryOperatorKind.Lt,
                        new IdentifierExpressionSyntax("iteration", wrapperSpan),
                        new LiteralExpressionSyntax(LiteralKind.Int, repeatCount, 0, '\0', "", wrapperSpan),
                        wrapperSpan),
                    new AssignmentExpressionSyntax(
                        AssignmentOperatorKind.Assign,
                        new IdentifierExpressionSyntax("iteration", wrapperSpan),
                        new BinaryExpressionSyntax(BinaryOperatorKind.Add,
                            new IdentifierExpressionSyntax("iteration", wrapperSpan),
                            new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", wrapperSpan),
                            wrapperSpan),
                        wrapperSpan),
                    new BlockSyntax
                    {
                        Span = wrapperSpan,
                        Statements = { new ExpressionStatementSyntax(
                            new InvocationExpressionSyntax(methodGroupExpression(owner, testMethod.Name), wrapperSpan), wrapperSpan) },
                    }, wrapperSpan));
                var wrapper = new MethodSymbol(testMethod.Name + "_Wiederholt", _voidType, MemberFlags.Static | MemberFlags.Public, owner, wrapperBlock);
                owner.Methods.Add(wrapper);
                BindMethodBody(owner, wrapper);
                registered = wrapper;
            }

            var addCall = new InvocationExpressionSyntax(
                new MemberAccessExpressionSyntax(
                    new IdentifierExpressionSyntax("runner", SourceSpan.None), "Add", SourceSpan.None),
                SourceSpan.None);
            addCall.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', name, SourceSpan.None));
            addCall.Arguments.Add(methodGroupExpression(owner, registered.Name));

            if (skipOs.Length > 0)
            {
                // [SkipOnOs]: LAUFZEIT-Prüfung — passt das Betriebssystem,
                // überspringen (runner.Skip zählt ⊘), sonst registrieren.
                var skipCall = new InvocationExpressionSyntax(
                    new MemberAccessExpressionSyntax(
                        new IdentifierExpressionSyntax("runner", SourceSpan.None), "Skip", SourceSpan.None),
                    SourceSpan.None);
                skipCall.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', name, SourceSpan.None));
                skipCall.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0',
                    "nicht kompatibel mit " + skipOs, SourceSpan.None));
                mainBody.Statements.Add(new IfStatementSyntax(
                    OsVergleich(skipOs),
                    new BlockSyntax
                    {
                        Span = SourceSpan.None,
                        Statements = { new ExpressionStatementSyntax(skipCall, SourceSpan.None) },
                    },
                    new BlockSyntax
                    {
                        Span = SourceSpan.None,
                        Statements = { new ExpressionStatementSyntax(addCall, SourceSpan.None) },
                    },
                    SourceSpan.None));
            }
            else
            {
                mainBody.Statements.Add(new ExpressionStatementSyntax(addCall, SourceSpan.None));
            }
        }

        var runAll = new InvocationExpressionSyntax(
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax("runner", SourceSpan.None), "RunAll", SourceSpan.None),
            SourceSpan.None);
        mainBody.Statements.Add(new ReturnStatementSyntax(runAll, SourceSpan.None));

        var argsTyp = new TypeSyntax("string[]", true, SourceSpan.None);
        var mainDecl = new MethodDeclarationSyntax(
            new TypeSyntax("int", false, SourceSpan.None), "Main", mainBody, SourceSpan.None);
        mainDecl.Modifiers.Add(new HelixToken(HelixTokenKind.StaticKw, "static", 0, "", SourceSpan.None));
        mainDecl.Parameters.Add(new ParameterSyntax(argsTyp, "args", SourceSpan.None));
        mainDecl.Doc = "Vom Compiler erzeugter Testlauf (helix test).";

        // Synthetische Klasse deklarieren, binden und VORNE einreihen,
        // damit die Laufzeit ihren Main zuerst findet.
        var typ = TypeSymbol.InternalClass("__TestRunner", "", classInfo);
        typ.Flags |= TypeFlags.Public;
        _internalByName[typ.FullName] = typ;
        _internalTypes.Insert(0, typ);
        _classFile[classInfo] = ("", new List<string>());

        var method = new MethodSymbol("Main", _intType, MemberFlags.Static | MemberFlags.Public, typ, mainBody);
        method.Parameters.Add(new ParameterSymbol("args", TypeSymbol.ArrayType("string[]", TypeSymbol.CreatePrimitive("string", HelixPrimitiveKind.String))));
        typ.Methods.Add(method);
        _classFile[classInfo] = ("", new List<string>());

        var defaultCtor = new MethodSymbol(".ctor", _voidType, MemberFlags.Public, typ, new BlockSyntax());
        typ.Methods.Add(defaultCtor);
        BindMethodBody(typ, defaultCtor);

        // Pro Test eine RunN-Methode (Einzelausführung für die CLI):
        foreach (var (nr, name, timeout, _) in entries)
        {
            var (owner, testMethod) = tests.First(t => t.Owner.FullName + "::" + t.Method.Name == name);
            typ.Methods.Add(CreateSingleTest(typ, nr, name, owner, testMethod));
        }

        // Alle generierten Methoden binden (Main + RunN + Konstruktor).
        foreach (var method2 in typ.Methods.ToList())
        {
            if (method2.Body is null) continue;
            BindMethodBody(typ, method2);
        }

        EntryPoint = method;
    }

    /// <summary>
    /// Records-Stil: Structs ohne eigene Operator-Verkettung bekommen
    /// op_Equality/op_Inequality über ALLE Instanz-Felder generiert
    /// (Property-Backings zählen mit — sie tragen die Property-Werte).
    /// Enums und Typen mit eigener op_Equality bleiben unberührt.
    /// </summary>
    private void GenerateStructEquality()
    {
        foreach (var type in _internalTypes)
        {
            if (!type.Flags.HasFlag(Helix.Common.TypeFlags.Struct)) continue;
            if (type.Flags.HasFlag(Helix.Common.TypeFlags.Enum)) continue;
            if (type.GetMethodCandidates("op_Equality").Any()) continue;

            var span = SourceSpan.None;
            var felder = type.Fields.Where(f => !f.IsStatic).ToList();

            // op_Equality: a.f1 == b.f1 && a.f2 == b.f2 ... (leere Struct: true).
            var eqBlock = new BlockSyntax { Span = span };
            ExpressionSyntax gleichheit = new LiteralExpressionSyntax(LiteralKind.True, 0, 0, '\0', "", span);
            foreach (var field in felder)
            {
                var vergleich = new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                    new MemberAccessExpressionSyntax(new IdentifierExpressionSyntax("a", span), field.Name, span),
                    new MemberAccessExpressionSyntax(new IdentifierExpressionSyntax("b", span), field.Name, span),
                    span);
                gleichheit = new BinaryExpressionSyntax(BinaryOperatorKind.AndAnd, gleichheit, vergleich, span);
            }
            eqBlock.Statements.Add(new ReturnStatementSyntax(gleichheit, span));
            var equalsMethod = new MethodSymbol("op_Equality", _boolType, MemberFlags.Static | MemberFlags.Public, type, eqBlock);
            equalsMethod.Parameters.Add(new ParameterSymbol("a", type));
            equalsMethod.Parameters.Add(new ParameterSymbol("b", type));
            type.Methods.Add(equalsMethod);

            // op_Inequality: return !(a == b);
            var ineqBlock = new BlockSyntax { Span = span };
            var gleichheitsAufruf = new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                new IdentifierExpressionSyntax("a", span),
                new IdentifierExpressionSyntax("b", span),
                span);
            ineqBlock.Statements.Add(new ReturnStatementSyntax(
                new UnaryExpressionSyntax(UnaryOperatorKind.Not, gleichheitsAufruf, span), span));
            var notEqualsMethod = new MethodSymbol("op_Inequality", _boolType, MemberFlags.Static | MemberFlags.Public, type, ineqBlock);
            notEqualsMethod.Parameters.Add(new ParameterSymbol("a", type));
            notEqualsMethod.Parameters.Add(new ParameterSymbol("b", type));
            type.Methods.Add(notEqualsMethod);
        }
    }

    /// <summary>Hilfsfunktion: Console.WriteLine("...")-Anweisung bauen.</summary>
    private static ExpressionStatementSyntax WriteLineAnweisung(string text)
    {
        var call = new InvocationExpressionSyntax(
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax("System.Console", SourceSpan.None), "WriteLine", SourceSpan.None),
            SourceSpan.None);
        call.Arguments.Add(new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', text, SourceSpan.None));
        return new ExpressionStatementSyntax(call, SourceSpan.None);
    }

    /// <summary>
    /// Bedingung "System.Environment.GetOsName() == os" für generierten Code
    /// ([SkipOnOs]-Prüfungen im Listenmodus, in der Registrierung und in RunN).
    /// &lt;/summary&gt;
    private static ExpressionSyntax OsVergleich(string os)
    {
        return new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
            new InvocationExpressionSyntax(
                new MemberAccessExpressionSyntax(
                    new IdentifierExpressionSyntax("System.Environment", SourceSpan.None), "GetOsName", SourceSpan.None),
                SourceSpan.None),
            new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', os, SourceSpan.None),
            SourceSpan.None);
    }

    /// <summary>
    /// Erzeugt RunN: führt GENAU einen Test aus (mit ✓/✗-Ausgabe) und
    /// liefert 0 (bestanden) / 1 (fehlgeschlagen) als Exit-Code. Honoriert
    /// [Repeat(n)] (Test läuft n-mal) und [SkipOnOs("os")] (⊘ + Exit 0, wenn
    /// das aktuelle Betriebssystem passt).
    /// </summary>
    private MethodSymbol CreateSingleTest(TypeSymbol typ, int nr, string name, TypeSymbol owner, MethodSymbol test)
    {
        var span = SourceSpan.None;
        var block = new BlockSyntax { Span = span };
        var method = new MethodSymbol("Run" + nr, _intType, MemberFlags.Static | MemberFlags.Public, typ, block);

        // [SkipOnOs("os")]: zur Laufzeit prüfen — ⊘-Ausgabe + Exit 0.
        var skipOsAttribute = test.Attributes.FirstOrDefault(a => a.Name == "SkipOnOs");
        string skipOs = skipOsAttribute != null ? skipOsAttribute.ValueAsText() : "";
        if (skipOs.Length > 0)
        {
            var osIf = new IfStatementSyntax(
                new BinaryExpressionSyntax(BinaryOperatorKind.Eq,
                    new InvocationExpressionSyntax(
                        new MemberAccessExpressionSyntax(
                            new IdentifierExpressionSyntax("System.Environment", SourceSpan.None), "GetOsName", SourceSpan.None),
                        SourceSpan.None),
                    new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', skipOs, span),
                    SourceSpan.None),
                new BlockSyntax
                {
                    Span = span,
                    Statements = { WriteLineAnweisung("  ⊘ " + name + " — übersprungen: nicht kompatibel mit " + skipOs),
                        new ReturnStatementSyntax(
                            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", span), span) },
                }, null, span);
            block.Statements.Add(osIf);
        }

        // [Repeat(n)]: der Test läuft n-mal in einer Schleife (Default 1).
        var repeatAttribut = test.Attributes.FirstOrDefault(a => a.Name == "Repeat");
        int repeatCount = repeatAttribut != null ? (int)repeatAttribut.IntValue : 1;
        if (repeatCount < 1) { repeatCount = 1; }

        // try { [n×] Test(); Console.WriteLine("  ✓ name"); return 0; }
        var tryBlock = new BlockSyntax { Span = span };
        var testCall = new ExpressionStatementSyntax(
            new InvocationExpressionSyntax(methodGroupExpression(owner, test.Name), span), span);
        if (repeatCount == 1)
        {
            tryBlock.Statements.Add(testCall);
        }
        else
        {
            var loopBody = new BlockSyntax { Span = span };
            loopBody.Statements.Add(testCall);
            tryBlock.Statements.Add(new ForStatementSyntax(
                new LocalDeclarationStatementSyntax(new TypeSyntax("int", false, span), span)
                {
                    Declarators = { new VariableDeclaratorSyntax("iteration",
                        new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", span), span) },
                },
                new BinaryExpressionSyntax(BinaryOperatorKind.Lt,
                    new IdentifierExpressionSyntax("iteration", span),
                    new LiteralExpressionSyntax(LiteralKind.Int, repeatCount, 0, '\0', "", span),
                    span),
                new AssignmentExpressionSyntax(
                    AssignmentOperatorKind.Assign,
                    new IdentifierExpressionSyntax("iteration", span),
                    new BinaryExpressionSyntax(BinaryOperatorKind.Add,
                        new IdentifierExpressionSyntax("iteration", span),
                        new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", span),
                        span),
                    span),
                loopBody, span));
        }
        tryBlock.Statements.Add(WriteLineAnweisung("  ✓ " + name));
        tryBlock.Statements.Add(new ReturnStatementSyntax(
            new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", span), span));

        // catch (System.UnitTest.AssertionException f) { ✗ + return 1; }
        var assertionCatch = new CatchClauseSyntax(
            new TypeSyntax("System.UnitTest.AssertionException", false, span), "f",
            new BlockSyntax
            {
                Span = span,
                Statements =
                {
                    new ExpressionStatementSyntax(
                        new InvocationExpressionSyntax(
                            new MemberAccessExpressionSyntax(
                                new IdentifierExpressionSyntax("System.Console", span), "WriteLine", span),
                            span),
                        span),
                    new ReturnStatementSyntax(
                        new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", span), span),
                },
            }, span);
        // Die ✗-Zeile: "  ✗ name — " + f.Message
        var assertionCall = (InvocationExpressionSyntax)((ExpressionStatementSyntax)assertionCatch.Body.Statements[0]).Expression;
        assertionCall.Arguments.Add(new BinaryExpressionSyntax(BinaryOperatorKind.Add,
            new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', "  ✗ " + name + " — ", span),
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax("f", span), "Message", span),
            span));

        // catch (Exception e) { ✗ Ausnahme + return 1; }
        var exceptionCatch = new CatchClauseSyntax(
            new TypeSyntax("System.Exception", false, span), "e",
            new BlockSyntax
            {
                Span = span,
                Statements =
                {
                    new ExpressionStatementSyntax(
                        new InvocationExpressionSyntax(
                            new MemberAccessExpressionSyntax(
                                new IdentifierExpressionSyntax("System.Console", span), "WriteLine", span),
                            span),
                        span),
                    new ReturnStatementSyntax(
                        new LiteralExpressionSyntax(LiteralKind.Int, 1, 0, '\0', "", span), span),
                },
            }, span);
        var exceptionCall = (InvocationExpressionSyntax)((ExpressionStatementSyntax)exceptionCatch.Body.Statements[0]).Expression;
        exceptionCall.Arguments.Add(new BinaryExpressionSyntax(BinaryOperatorKind.Add,
            new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', "  ✗ " + name + " — Ausnahme: ", span),
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax("e", span), "Message", span),
            span));

        var tryStmt = new TryStatementSyntax(tryBlock, span);
        tryStmt.Catches.Add(assertionCatch);
        tryStmt.Catches.Add(exceptionCatch);
        block.Statements.Add(tryStmt);

        method.TotalLocalSlots = 1; // kein this (statisch)
        return method;
    }

    /// <summary>
    /// Baut den Ausdruck für eine Methodengruppe als dotted path:
    /// "Demo.Tests.TestAdd" -> MemberAccess(MemberAccess(Demo, Tests), TestAdd).
    /// </summary>
    private ExpressionSyntax methodGroupExpression(TypeSymbol owner, string methodName)
    {
        var teile = new List<string>();
        teile.AddRange(owner.FullName.Split('.'));
        teile.Add(methodName);

        ExpressionSyntax expression = new IdentifierExpressionSyntax(teile[0], SourceSpan.None);
        for (int i = 1; i < teile.Count; i++)
        {
            expression = new MemberAccessExpressionSyntax(expression, teile[i], SourceSpan.None);
        }
        return expression;
    }

    /// <summary>
    /// Wandelt ein geparstes Attribut in die serialisierbare Form um.
    /// Nur Literale sind erlaubt (int, long, double, char, string, bool).
    /// </summary>
    private Helix.Common.AttributeEntry AttributeFromSyntax(AttributeSyntax attribut)
    {
        var entry = new Helix.Common.AttributeEntry { Name = attribut.Name };
        if (attribut.Value is null) return entry;

        if (attribut.Value is not LiteralExpressionSyntax literal)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2160",
                $"Attribut '{attribut.Name}': Nur Literale sind als Argument erlaubt.", attribut.Span);
            return entry;
        }
        switch (literal.Kind)
        {
            case LiteralKind.Int: entry.Kind = 1; entry.IntValue = literal.IntValue; break;
            case LiteralKind.Long: entry.Kind = 1; entry.IntValue = (long)literal.DoubleValue; break;
            case LiteralKind.Double: entry.Kind = 2; entry.DoubleValue = literal.DoubleValue; break;
            case LiteralKind.Char: entry.Kind = 3; entry.CharValue = literal.CharValue; break;
            case LiteralKind.String: entry.Kind = 4; entry.StringValue = literal.StringValue; break;
            case LiteralKind.True: entry.Kind = 5; break;
            case LiteralKind.False: entry.Kind = 6; break;
            default:
                _diag.Add(DiagnosticSeverity.Error, "HX2160",
                    $"Attribut '{attribut.Name}': Dieses Literal ist als Argument nicht erlaubt.", attribut.Span);
                break;
        }
        return entry;
    }

    /// <summary>Überträgt die Attribute einer Deklaration auf ein Symbol.</summary>
    private void TransferAttributes(List<AttributeSyntax> source, List<Helix.Common.AttributeEntry> target)
    {
        foreach (var a in source) target.Add(AttributeFromSyntax(a));
    }

    /// <summary>Löst einen geschriebenen Typnamen auf (Primitives, intern, extern, Arrays).
    /// primitiveAlias=false liefert die rohen Brückenklassen (für die interne
    /// Member-Suche der Primitives).</summary>
    public TypeSymbol? TryResolveTypeName(string written, bool primitiveAlias = true)
    {
        switch (written)
        {
            case "int": return _intType;
            case "long": return _longType;
            case "float": return _doubleType;  // float = Alias für double (v1)
            case "byte": return _byteType;
            case "double": return _doubleType;
            case "char": return _charType;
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

        if (written.Contains('<'))
        {
            var instance = ResolveGenericInstance(written, "", new List<string>());
            if (instance != null) return instance;
        }

        if (_internalByName.TryGetValue(written, out var internalType)) return primitiveAlias ? WithPrimitiveAlias(internalType) : internalType;
        if (_externalByName.TryGetValue(written, out var externalType)) return primitiveAlias ? WithPrimitiveAlias(externalType) : externalType;
        return null;
    }

    /// <summary>
    /// .NET-Aliase: Die Brückenklassen-Namen sind dieselben Typen wie die
    /// Primitives (in C# sind "int" und "System.Int32" identisch). Der Alias
    /// greift nur für die BCL-Brückenklassen selbst — gleichnamige Nutzertypen
    /// bleiben unangetastet.
    /// </summary>
    private TypeSymbol WithPrimitiveAlias(TypeSymbol typ)
    {
        return typ.FullName switch
        {
            "System.String" => _stringType,
            "System.Int32" => _intType,
            "System.Int64" => _longType,
            "System.Double" => _doubleType,
            "System.Char" => _charType,
            "System.Boolean" => _boolType,
            "System.Byte" => _byteType,
            _ => typ,
        };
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
                var symbol = TypeSymbol.ExternalClass(definition);

                // Generische Definitionen (Name enthält "<Typparameter>"): in
                // die Generics-Registry unter dem Basisnamen eintragen.
                int lt = typeName.IndexOf('<');
                if (lt > 0)
                {
                    string baseName = typeName[..lt];
                    _genericDefinitions[baseName] = symbol;
                    // Typparameter als Symbole rekonstruieren.
                    string paramsText = typeName[(lt + 1)..^1];
                    foreach (string param in SplitGenericArgs(paramsText))
                    {
                        symbol.GenericParameters.Add(TypeSymbol.TypeParameter(param.Trim()));
                    }
                }
                _externalByName[typeName] = symbol;
            }
        }

        // SystemObjectClass/ExceptionClass werden nach DeclareInternalTypes gesetzt.
    }

    /// <summary>
    /// Löst einen Typ-Verweis aus einem externen Archiv auf – inklusive
    /// Typparametern der umgebenden generischen Definition ("IEnumerator<T>").
    /// </summary>
    private TypeSymbol? ReadExternalType(string typeRef, Dictionary<string, TypeSymbol> typparameter)
    {
        // Typparameter direkt auflösen ("T", "T[]").
        string kern = typeRef.EndsWith("[]") ? typeRef[..^2] : typeRef;
        if (typparameter.TryGetValue(kern, out var tp))
        {
            return typeRef.EndsWith("[]") ? TypeSymbol.ArrayType(typeRef, tp) : tp;
        }

        // Typparameter INNERHALB generischer Verweise ("IEnumerator<T>").
        if (typeRef.Contains('<') && typeRef.EndsWith(">"))
        {
            int lt2 = typeRef.IndexOf('<');
            string baseName = typeRef[..lt2];
            string innerArgs = typeRef[(lt2 + 1)..^1];

            var argStrings = SplitGenericArgs(innerArgs);
            // Aritätsgewusst: "Func<T, U, R>" braucht die 3-stellige Variante —
            // die erste Namens-Übereinstimmung wäre "Func<TResult>" (1 TP).
            TypeSymbol? definition = null;
            foreach (var kv in _externalByName)
            {
                int extLt = kv.Key.IndexOf('<');
                if (extLt <= 0) continue;
                if ((kv.Key[..extLt] == baseName || kv.Key.EndsWith("." + baseName))
                    && kv.Value.IsGenericDefinition
                    && kv.Value.GenericParameters.Count == argStrings.Count)
                {
                    definition = kv.Value;
                    break;
                }
            }
            if (definition is null || !definition.IsGenericDefinition)
            {
                definition = TryResolveTypeName(baseName);
            }
            if (definition is null || !definition.IsGenericDefinition) return null;
            if (argStrings.Count != definition.GenericParameters.Count) return null;
            var args2 = new List<TypeSymbol>();
            foreach (string argText in argStrings)
            {
                string trimmed = argText.Trim();
                TypeSymbol? arg;
                if (typparameter.TryGetValue(trimmed, out var tpArg))
                {
                    arg = tpArg;
                }
                else
                {
                    arg = TryResolveTypeName(trimmed);
                }
                if (arg is null) return null;
                args2.Add(arg);
            }

            string instanceName = definition.FullName[..definition.FullName.IndexOf('<')]
                + "<" + string.Join(", ", args2.Select(a => a.FullName)) + ">";
            if (_genericInstances.TryGetValue(instanceName, out var cachedInst))
                return cachedInst;
            var instance = TypeSymbol.GenericInstance(definition, args2);
            _genericInstances[instanceName] = instance;
            _internalByName[instanceName] = instance;
            return instance;
        }

        return TryResolveTypeName(typeRef);
    }

    /// <summary>Nachdem alle Typen bekannt sind: Member der externen Typen einlesen.</summary>
    private void ImportExternalMembers()
    {
        foreach (var type in _externalByName.Values)
        {
            var def = type.ExternalDefinition!;

            // Typparameter für generische Definitionen (T -> TypeParameter-Symbol).
            var typparameter = new Dictionary<string, TypeSymbol>();
            foreach (var tp in type.GenericParameters)
            {
                typparameter[tp.FullName] = tp;
            }
            TypeSymbol? ReadType(string typeRef) => ReadExternalType(typeRef, typparameter);
            foreach (var fieldDef in def.Fields)
            {
                var fieldType = ReadType(fieldDef.TypeRef);
                if (fieldType is null) continue;
                // Enum-Konstanten mitnehmen (der Emitter liest sie für
                // ExpressionType-Werte; die Runtime für const-Referenzen).
                type.Fields.Add(new FieldSymbol(fieldDef.Name, fieldType, fieldDef.Flags, type)
                {
                    ConstValue = fieldDef.Constant,
                });
            }
            foreach (var methodDef in def.Methods)
            {
                // Methoden-eigene Typparameter zusätzlich auflösen können
                // (z. B. "T" bei Equal<T>(T, T) – die Typparameter der
                // KLASSE reichen dafür nicht aus).
                var methodTypeParams = new Dictionary<string, TypeSymbol>(typparameter);
                foreach (string typparam in methodDef.TypeParameters)
                {
                    methodTypeParams[typparam] = TypeSymbol.TypeParameter(typparam);
                }
                TypeSymbol? ReadMethodType(string typeRef) => ReadExternalType(typeRef, methodTypeParams);

                var returnType = ReadMethodType(methodDef.ReturnTypeRef);
                if (returnType is null) continue;
                var method = new MethodSymbol(methodDef.Name, returnType, methodDef.Flags, type, body: null);
                // params wird über das Flags-Bit serialisiert — für die
                // Überladungsprüfung am Aufrufort (Rest-Argumente als Array).
                method.IsParams = methodDef.Flags.HasFlag(MemberFlags.Params);
                foreach (string typparam in methodDef.TypeParameters)
                {
                    method.TypeParameters.Add(typparam);
                }
                for (int pi = 0; pi < methodDef.ParamTypeRefs.Count; pi++)
                {
                    var paramType = ReadMethodType(methodDef.ParamTypeRefs[pi]);
                    if (paramType is null) { method = null!; break; }
                    var parameter = new ParameterSymbol("p" + pi, paramType);

                    // Default-Werte aus dem Archiv zurück in Literale übersetzen.
                    if (pi < methodDef.ParamDefaults.Count)
                    {
                        var d = methodDef.ParamDefaults[pi];
                        var span = SourceSpan.None;
                        parameter.DefaultValue = d.Kind switch
                        {
                            1 => new LiteralExpressionSyntax(LiteralKind.Int, d.IntValue, 0, '\0', "", span),
                            2 => new LiteralExpressionSyntax(LiteralKind.Double, 0, d.DoubleValue, '\0', "", span),
                            3 => new LiteralExpressionSyntax(LiteralKind.Char, 0, 0, (char)d.IntValue, "", span),
                            4 => new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', d.StringValue, span),
                            5 => new LiteralExpressionSyntax(LiteralKind.True, 0, 0, '\0', "", span),
                            6 => new LiteralExpressionSyntax(LiteralKind.False, 0, 0, '\0', "", span),
                            7 => new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", span),
                            _ => null,
                        };
                    }
                    method.Parameters.Add(parameter);
                }
                if (method != null) type.Methods.Add(method);
            }
            foreach (var propDef in def.Properties)
            {
                var propType = ReadType(propDef.TypeRef);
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
            if (baseRef.Length > 0)
            {
                type.BaseType = TryResolveTypeName(baseRef);
            }

            // Interface-Refs importieren (für Zuweisungen, is, foreach).
            // Bei generischen Definitionen werden Typparameter aufgelöst
            // ("IEnumerable<T>" mit T als Typparameter von List<T>).
            var typparameterFuerIfaces = new Dictionary<string, TypeSymbol>();
            foreach (var tp in type.GenericParameters)
            {
                typparameterFuerIfaces[tp.FullName] = tp;
            }
            foreach (string ifaceRef in type.ExternalDefinition!.InterfaceRefs)
            {
                TypeSymbol? iface = ReadExternalType(ifaceRef, typparameterFuerIfaces);
                if (iface != null) type.Interfaces.Add(iface);
            }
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
            foreach (var enumDecl in unit.Enums)
            {
                DeclareEnum(enumDecl, "", usingNames);
            }
            foreach (var ifaceDecl in unit.Interfaces)
            {
                DeclareInterface(ifaceDecl, "", usingNames);
            }
        }
    }

    /// <summary>
    /// Deklariert ein Interface: ein Typ mit Interface-Flag, dessen Methoden
    /// abstrakte Signaturen ohne Rumpf sind.
    /// </summary>
    private void DeclareInterface(InterfaceDeclarationSyntax decl, string ns, List<string> usings)
    {
        string fullName = ns.Length == 0 ? decl.Name : ns + "." + decl.Name;
        if (_internalByName.ContainsKey(fullName))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2002",
                $"Der Typ '{fullName}' ist bereits deklariert.", decl.Span);
            return;
        }

        var synthetisch = new ClassDeclarationSyntax { Name = decl.Name };
        var type = TypeSymbol.InternalClass(fullName, ns, synthetisch);
        type.InterfaceDeclaration = decl;
        type.InterfaceFileScope = (ns, usings);
        type.Flags = TypeFlags.Interface | (decl.IsPublic ? TypeFlags.Public : TypeFlags.Internal);

        // Typparameter: "interface IEnumerable<T>" -> FullName mit <T>-Suffix.
        if (decl.TypeParameters.Count > 0)
        {
            string argsText = string.Join(", ", decl.TypeParameters);
            type.FullName = fullName + "<" + argsText + ">";
            foreach (string paramName in decl.TypeParameters)
            {
                type.GenericParameters.Add(TypeSymbol.TypeParameter(paramName));
            }
            _genericDefinitions[fullName] = type;
        }

        _internalByName[type.FullName] = type;
        _internalTypes.Add(type);
    }

    /// <summary>
    /// Löst die Member-Typen der Interfaces auf – NACH allen Deklarationen,
    /// damit Interfaces sich gegenseitig referenzieren können.
    /// </summary>
    private void ResolveInterfaceMembers()
    {
        foreach (var type in _internalTypes)
        {
            if (!type.IsInterface) continue;
            _currentGenericOwner = type.IsGenericDefinition ? type : null;
            var decl = type.InterfaceDeclaration!;
            var (ns, usings) = type.InterfaceFileScope;

            foreach (var methodDecl in decl.Methods)
            {
                var returnType = ResolveTypeSyntax(methodDecl.ReturnType, ns, usings, methodDecl.Span);
                if (returnType is null) continue;
                var method = new MethodSymbol(methodDecl.Name, returnType,
                    MemberFlags.Public | MemberFlags.Abstract, type, body: null);
                foreach (var paramSyntax in methodDecl.Parameters)
                {
                    var paramType = ResolveTypeSyntax(paramSyntax.Type, ns, usings, paramSyntax.Span);
                    if (paramType is null) continue;
                    method.Parameters.Add(new ParameterSymbol(paramSyntax.Name, paramType));
                }
                type.Methods.Add(method);
            }

            foreach (var propDecl in decl.Properties)
            {
                var propType = ResolveTypeSyntax(propDecl.Type, ns, usings, propDecl.Span);
                if (propType is null) continue;
                var prop = new PropertySymbol(propDecl.Name, propType, MemberFlags.Public | MemberFlags.Abstract, type);
                foreach (var accessor in propDecl.Accessors)
                {
                    bool isGet = accessor.Kind == HelixTokenKind.GetKw;
                    var name = isGet ? prop.GetterName : prop.SetterName;
                    var method = new MethodSymbol(name, isGet ? propType : _voidType,
                        MemberFlags.Public | MemberFlags.Abstract, type, body: null);
                    if (isGet) prop.Getter = method; else prop.Setter = method;
                    type.Methods.Add(method);
                }
                type.Properties.Add(prop);
            }
        }
    }

    /// <summary>
    /// Deklariert ein enum: ein Typ mit statischen const-int-Feldern. Dadurch
    /// funktionieren Zugriffe wie "Farbe.Rot" über die bestehende const-Logik,
    /// und zur Laufzeit sind enum-Werte ganz normale ints.
    /// </summary>
    private void DeclareEnum(EnumDeclarationSyntax decl, string ns, List<string> usings)
    {
        string fullName = ns.Length == 0 ? decl.Name : ns + "." + decl.Name;
        if (_internalByName.ContainsKey(fullName))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2002",
                $"Der Typ '{fullName}' ist bereits deklariert.", decl.Span);
            return;
        }

        var type = TypeSymbol.InternalClass(fullName, ns, new ClassDeclarationSyntax { Name = decl.Name });
        type.Flags = TypeFlags.Enum | TypeFlags.Sealed | TypeFlags.Public;
        type.BaseType = SystemObjectClass;

        int nextValue = 0;
        foreach (var member in decl.Members)
        {
            int value = nextValue;
            if (member.Value != null)
            {
                if (member.Value is LiteralExpressionSyntax literal && literal.Kind == LiteralKind.Int)
                {
                    value = literal.IntValue;
                }
                else
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2134",
                        "enum-Werte müssen int-Literale sein.", member.Span);
                }
            }
            nextValue = value + 1;

            // Der Feld-Typ ist der enum-Typ selbst – dann hat "Farbe.Rot"
            // den Typ Farbe (und (int)Farbe.Rot ist der explizite Cast).
            type.Fields.Add(new FieldSymbol(member.Name, type,
                MemberFlags.Public | MemberFlags.Static | MemberFlags.Const, type)
            {
                ConstValue = value,
            });
        }

        _internalByName[fullName] = type;
        _internalTypes.Add(type);
    }

    private void CollectNamespaceTypes(NamespaceDeclarationSyntax ns, string prefix, List<string> usings)
    {
        string fullName = prefix.Length == 0 ? ns.Name : prefix + "." + ns.Name;
        foreach (var classDecl in ns.Classes) DeclareClass(classDecl, fullName, usings);
        foreach (var enumDecl in ns.Enums) DeclareEnum(enumDecl, fullName, usings);
        foreach (var ifaceDecl in ns.Interfaces) DeclareInterface(ifaceDecl, fullName, usings);
        foreach (var nested in ns.Nested) CollectNamespaceTypes(nested, fullName, usings);
    }

    private void DeclareClass(ClassDeclarationSyntax classDecl, string ns, List<string> usings)
    {
        string fullName = ns.Length == 0 ? classDecl.Name : ns + "." + classDecl.Name;

        // Generische Typen tragen den Typparameter-Suffix im Namen – so
        // koexistieren "Action" und "Action<T>" (wie in .NET).
        string prüfName = classDecl.TypeParameters.Count > 0
            ? fullName + "<" + string.Join(", ", classDecl.TypeParameters) + ">"
            : fullName;
        if (_internalByName.ContainsKey(prüfName))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2002",
                $"Der Typ '{prüfName}' ist bereits deklariert.", classDecl.Span);
            return;
        }

        classDecl.SetFullName(fullName);
        var flags = ClassFlagsFromSyntax(classDecl);
        var type = TypeSymbol.InternalClass(fullName, ns, classDecl);
        type.Flags = flags;

        // Delegat: Typ mit einer einzigen Signatur-Methode ".invoke".
        // Die VM erzeugt Instanzen (NewDelegate); die Klasse selbst hat
        // weder Felder noch einen Konstruktor.
        if (classDecl.IsDelegate)
        {
            flags |= TypeFlags.Delegate | TypeFlags.Sealed;
            type.Flags = flags;

            // Generische Delegaten: "delegate void Action<T>(T obj);"
            // -> FullName "System.Action<T>", Typparameter registrieren.
            if (classDecl.TypeParameters.Count > 0)
            {
                string argsText = string.Join(", ", classDecl.TypeParameters);
                type.FullName = fullName + "<" + argsText + ">";
                foreach (string paramName in classDecl.TypeParameters)
                {
                    type.GenericParameters.Add(TypeSymbol.TypeParameter(paramName));
                }
                _genericDefinitions[fullName] = type;
            }

            // Die Signatur ".invoke" auflösen – Typparameter sind im Scope
            // (_currentGenericOwner), damit "T" als Typ auflöst.
            _currentGenericOwner = type.IsGenericDefinition ? type : null;
            foreach (var member in classDecl.Members)
            {
                if (member is MethodDeclarationSyntax signatur)
                {
                    var rückgabe = ResolveTypeSyntax(signatur.ReturnType, ns, usings, signatur.Span);
                    if (rückgabe is null) { _currentGenericOwner = null; return; }
                    var method = new MethodSymbol(".invoke", rückgabe,
                        MemberFlags.Public | MemberFlags.Extern, type, body: null);
                    if (!BindParameters(method, signatur.Parameters, ns, usings, signatur.Span))
                    {
                        _currentGenericOwner = null;
                        return;
                    }
                    type.Methods.Add(method);
                }
            }
            _currentGenericOwner = null;

            _internalByName[type.FullName] = type;
            _internalTypes.Add(type);
            _classFile[classDecl] = (ns, usings);
            return;
        }

        // Struct: immutable Wertetyp — implizit sealed, BaseType = ValueType.
        if (classDecl.IsStruct)
        {
            flags |= TypeFlags.Struct | TypeFlags.Sealed;
            type.Flags = flags; // sonst fehlt das Struct-Bit im Archiv (Reflection!)
        }

        // Typparameter: "class List<T>" -> FullName "Demo.List<T>", Typparameter T.
        if (classDecl.TypeParameters.Count > 0)
        {
            string argsText = string.Join(", ", classDecl.TypeParameters);
            type.FullName = fullName + "<" + argsText + ">";
            foreach (string paramName in classDecl.TypeParameters)
            {
                type.GenericParameters.Add(TypeSymbol.TypeParameter(paramName));
            }
            _genericDefinitions[fullName] = type;
        }

        _internalByName[type.FullName] = type;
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
                HelixTokenKind.TestKw => TypeFlags.Test,
                HelixTokenKind.StaticKw => TypeFlags.Static,
                // extension impliziert statisch: Es gibt keine Instanzen —
                // der Empfänger kommt immer vom Aufrufort.
                HelixTokenKind.ExtensionKw => TypeFlags.Extension | TypeFlags.Static,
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
            if (type.IsEnum) continue; // enums erben nicht und haben keine Basisklasse
            _currentGenericOwner = type.IsGenericDefinition ? type : null;

            // Interfaces: ihre Basis-Interfaces auflösen (interface I2 : I1).
            if (type.IsInterface)
            {
                var ifaceDecl = type.InterfaceDeclaration!;
                foreach (string baseName in ifaceDecl.BaseInterfaceNames)
                {
                    var interfaceType = ResolveWrittenName(baseName, "", new List<string>());
                    if (interfaceType is null || !interfaceType.IsInterface)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2003",
                            $"'{baseName}' ist kein Interface.", ifaceDecl.Span);
                        continue;
                    }
                    type.Interfaces.Add(interfaceType);
                }
                continue;
            }

            var decl = type.Declaration!;
            var (ns, usings) = _classFile[decl];

            if (decl.BaseName is null)
            {
                // Structs erben von System.ValueType (statt direkt von Object).
                if (decl.IsStruct)
                {
                    type.BaseType = TryResolveTypeName("System.ValueType");
                }
                else if (decl.IsDelegate)
                {
                    // Delegaten erben von System.Delegate (wie in .NET) –
                    // dort liegen GetName/GetTarget/ToString.
                    type.BaseType = TryResolveTypeName("System.Delegate") ?? DefaultBase(type);
                }
                else
                {
                    type.BaseType = DefaultBase(type);
                }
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

            if (baseType.IsInterface)
            {
                // "class X : IEnumerable" – keine Basisklasse genannt.
                type.Interfaces.Add(baseType);
                type.BaseType = DefaultBase(type);
                baseType = null;
            }
            else if (!baseType.IsClass)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2004",
                    $"Von '{baseType.FullName}' kann nicht geerbt werden (nur Klassen).", decl.Span);
                continue;
            }

            if (baseType != null && !baseType.IsClass)
            {
                continue;
            }

            if (baseType != null && baseType.IsClass)
            {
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

            // Interfaces auflösen.
            foreach (string ifaceName in decl.InterfaceNames)
            {
                var iface = ResolveWrittenName(ifaceName, ns, usings);
                if (iface is null)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2003",
                        $"Das Interface '{ifaceName}' wurde nicht gefunden.", decl.Span);
                    continue;
                }
                if (!iface.IsInterface)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2143",
                        $"'{ifaceName}' ist kein Interface.", decl.Span);
                    continue;
                }
                type.Interfaces.Add(iface);
            }
        }
        _currentGenericOwner = null;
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
        // Enums (const-Felder beim Deklarieren), Interfaces (Member beim
        // Deklarieren) und Delegaten (.invoke bereits angelegt) brauchen
        // keine weitere Member-Deklaration.
        if (type.IsEnum || type.IsInterface || type.IsDelegateType) return;
        _currentGenericOwner = type.IsGenericDefinition ? type : null;
        var decl = type.Declaration!;
        var (ns, usings) = _classFile[decl];

        ValidateClassModifiers(type, decl);
        if (type.Flags.HasFlag(TypeFlags.Extension))
        {
            ValidateExtensionClass(type, decl, ns, usings);
        }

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

        _currentGenericOwner = null;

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

    /// <summary>
    /// Regeln für extension-Klassen: keine Instanzen (implizit statisch),
    /// keine Basisklasse, nur Methoden als Member. Öffentliche Methoden sind
    /// Erweiterungsmethoden auf dem Empfänger (Parameter am Klassenkopf).
    /// </summary>
    private void ValidateExtensionClass(TypeSymbol type, ClassDeclarationSyntax decl, string ns, List<string> usings)
    {
        if (decl.BaseName != null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2181",
                $"Die Erweiterungsklasse '{type.FullName}' kann keine Basisklasse haben.", decl.Span);
        }
        if (decl.ExtensionReceiverType is null || decl.ExtensionReceiverName is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2182",
                $"Die Erweiterungsklasse '{type.FullName}' braucht einen Empfänger: 'extension class {decl.Name}(Typ name)'.",
                decl.Span);
            return;
        }
        foreach (var member in decl.Members)
        {
            switch (member)
            {
                case FieldDeclarationSyntax:
                    _diag.Add(DiagnosticSeverity.Error, "HX2183",
                        $"Erweiterungsklassen können keine Felder haben ('{type.FullName}').", member.Span);
                    break;
                case PropertyDeclarationSyntax:
                    _diag.Add(DiagnosticSeverity.Error, "HX2184",
                        $"Erweiterungsklassen können keine Properties haben ('{type.FullName}') — Erweiterungs-Properties kommen später.",
                        member.Span);
                    break;
                case ConstructorDeclarationSyntax:
                    _diag.Add(DiagnosticSeverity.Error, "HX2185",
                        $"Erweiterungsklassen haben keine Konstruktoren ('{type.FullName}') — es gibt keine Instanzen.",
                        member.Span);
                    break;
            }
        }
        // Empfänger-Typ jetzt auflösen (mit Klassen-Typparametern im Scope),
        // damit Fehlermeldungen früh kommen.
        _currentMethodTypeParams = null;
        ResolveTypeSyntax(decl.ExtensionReceiverType, ns, usings, decl.Span);
    }

    /// <summary>
    /// Extension-Suche: Findet in den sichtbaren extension-Klassen (eigenes
    /// Archiv + referenzierte Bibliotheken, gefiltert über using/Namespace)
    /// eine öffentliche Methode, deren Empfänger (Parameter 0) zum Wert-Typ
    /// passt. Liefert die Methode mit substituierten Typparametern.
    /// </summary>
    public MethodSymbol? FindExtensionMethod(TypeSymbol valueType, string methodName, string ns, List<string> usings,
        out Dictionary<string, TypeSymbol>? substitutionsMap)
    {
        substitutionsMap = null;
        foreach (var classInfo in VisibleExtensionClasses(ns, usings))
        {
            if (System.Environment.GetEnvironmentVariable("HELIX_TRACE_EXT") != null)
                System.Console.Error.WriteLine($"[TRACE-FE] Klasse {classInfo.FullName} Methoden=[{string.Join(",", classInfo.Methods.Select(m => m.Name))}] gesucht={methodName}");
            foreach (var method in classInfo.Methods)
            {
                if (method.Name != methodName) continue;
                if (!method.IsStatic || !method.Flags.HasFlag(MemberFlags.Public)) continue;
                if (method.Parameters.Count == 0) continue;
                var map = MatchReceiver(method.Parameters[0].Type, valueType);
                if (map == null) continue;
                if (map.Count == 0) return method;
                substitutionsMap = map;
                return SubstituteReceiverArgs(method, map);
            }
        }
        return null;
    }

    /// <summary>Alle extension-Klassen, die im Kontext (using/Namespace) sichtbar sind.</summary>
    private IEnumerable<TypeSymbol> VisibleExtensionClasses(string ns, List<string> usings)
    {
        foreach (var typ in _internalTypes)
        {
            if (!typ.Flags.HasFlag(TypeFlags.Extension)) continue;
            if (IsExtensionVisible(typ, ns, usings)) yield return typ;
        }
        foreach (var typ in _externalByName.Values)
        {
            if (!typ.Flags.HasFlag(TypeFlags.Extension)) continue;
            if (IsExtensionVisible(typ, ns, usings)) yield return typ;
        }
    }

    /// <summary>
    /// Sichtbar wie jeder Typ: über den eigenen Namespace-Aufwärtsweg oder
    /// ein using (gleiche Auflösung wie ResolveWrittenName).
    /// </summary>
    private bool IsExtensionVisible(TypeSymbol typ, string ns, List<string> usings)
    {
        var shortName = typ.FullName.Contains('<')
            ? typ.FullName[..typ.FullName.IndexOf('<')]
            : typ.FullName;
        if (shortName.Contains('.'))
        {
            shortName = shortName[(shortName.LastIndexOf('.') + 1)..];
        }
        var parts = ns.Length == 0 ? Array.Empty<string>() : ns.Split('.');
        for (int i = parts.Length; i >= 0; i--)
        {
            string candidate = i == 0 ? shortName : string.Join(".", parts.Take(i)) + "." + shortName;
            if (IsRegistered(_internalByName, candidate, typ)) return true;
            if (IsRegistered(_externalByName, candidate, typ)) return true;
        }
        foreach (string u in usings)
        {
            string candidate = u + "." + shortName;
            if (IsRegistered(_internalByName, candidate, typ)) return true;
            if (IsRegistered(_externalByName, candidate, typ)) return true;
        }
        return false;
    }

    /// <summary>Sucht einen Typ unter seinem Namen (generische Klassen unter "Name&lt;T&gt;").</summary>
    private static bool IsRegistered(Dictionary<string, TypeSymbol> dict, string candidate, TypeSymbol typ)
    {
        if (dict.TryGetValue(candidate, out var t) && t == typ) return true;
        foreach (var entry in dict)
        {
            if (entry.Key.Length > candidate.Length
                && entry.Key.StartsWith(candidate + "<", StringComparison.Ordinal)
                && entry.Value == typ)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Passt der Empfänger-Typ (Parameter 0) zum Wert-Typ? Liefert die
    /// Substitutions-Map für Klassen-Typparameter (null = kein Match).
    /// Generische Empfänger ("IEnumerable&lt;T&gt;") matchen über die
    /// implementierten Interfaces des Wert-Typs (List&lt;int&gt; -> T=int).
    /// </summary>
    private Dictionary<string, TypeSymbol>? MatchReceiver(TypeSymbol empfänger, TypeSymbol valueType)
    {
        var map = new Dictionary<string, TypeSymbol>();

        if (MatchReceiverExact(empfänger, valueType, map)) return map;

        // Interface-Empfänger: Wert-Typ implementiert ihn (inkl. geerbter).
        foreach (var iface in valueType.Interfaces)
        {
            map.Clear();
            if (MatchReceiverExact(empfänger, iface, map)) return map;
        }
        return null;
    }

    /// <summary>Direkter Vergleich: identisch oder generische Unifikation.</summary>
    private bool MatchReceiverExact(TypeSymbol empfänger, TypeSymbol valueType, Dictionary<string, TypeSymbol> map)
    {
        if (empfänger.FullName == valueType.FullName) return true;

        // Generisch: "IEnumerable<T>" (Empfänger) vs. "IEnumerable<int>" (Wert).
        if (empfänger.IsGenericInstance && valueType.IsGenericInstance
            && empfänger.GenericDefinition == valueType.GenericDefinition)
        {
            for (int i = 0; i < empfänger.GenericArguments.Count; i++)
            {
                var receiverArg = empfänger.GenericArguments[i];
                var valueArg = valueType.GenericArguments[i];
                if (receiverArg.IsTypeParameter)
                {
                    map[receiverArg.FullName] = valueArg;
                }
                else if (receiverArg.FullName != valueArg.FullName)
                {
                    return false; // konkrete Argumente müssen übereinstimmen
                }
            }
            return true;
        }
        return false;
    }

    /// <summary>Substituiert Klassen-Typparameter in der Methoden-Signatur (wie InstantiateGenericMethod).</summary>
    public MethodSymbol SubstituteReceiverArgs(MethodSymbol definition, Dictionary<string, TypeSymbol> map)
    {
        var instance = new MethodSymbol(definition.Name,
            TypeSymbol.SubstituteType(definition.ReturnType, map), definition.Flags, definition.Owner, definition.Body);
        foreach (var param in definition.Parameters)
        {
            instance.Parameters.Add(new ParameterSymbol(param.Name, TypeSymbol.SubstituteType(param.Type, map))
            {
                Slot = param.Slot,
                DefaultValue = param.DefaultValue,
            });
        }
        // Methoden-Typparameter bleiben (für die Inferenz am Aufrufort).
        foreach (string tp in definition.TypeParameters)
        {
            instance.TypeParameters.Add(tp);
        }
        instance.IsParams = definition.IsParams;
        instance.GenericDefinition = definition; // Methoden-Ref zeigt auf die Definition
        return instance;
    }

    private void ValidateClassModifiers(TypeSymbol type, ClassDeclarationSyntax decl)
    {
        // Structs: implizit sealed, keine Basisklasse (nur ValueType), keine abstract.
        if (decl.IsStruct)
        {
            if (decl.BaseName != null && decl.BaseName != "System.ValueType" && decl.BaseName != "ValueType")
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2150",
                    $"Structs können nur von System.ValueType erben (nicht von '{decl.BaseName}').", decl.Span);
            }
            if (type.IsAbstractClass)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2151",
                    "Structs können nicht abstract sein.", decl.Span);
            }
        }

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
        var attributeEinträge = new List<Helix.Common.AttributeEntry>();
        TransferAttributes(decl.Attributes, attributeEinträge);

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

            // Struct-Felder sind immer readonly (immutable by default).
            if (type.Declaration?.IsStruct == true && !flags.HasFlag(MemberFlags.Const))
            {
                flags |= MemberFlags.ReadOnly;
            }
            var field = new FieldSymbol(declarator.Name, fieldType, flags, type);
            field.Doc = decl.Doc;
            field.Attributes.AddRange(attributeEinträge);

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
        // Typparameter der Methode VOR Rückgabetyp/Parametern registrieren –
        // auch Rückgabetyp und Parameter dürfen sie verwenden (wie in C#).
        _currentMethodTypeParams = new Dictionary<string, TypeSymbol>();
        foreach (string typparam in decl.TypeParameters)
        {
            _currentMethodTypeParams[typparam] = TypeSymbol.TypeParameter(typparam);
        }

        var flags = MemberFlagsFromSyntax(decl.Modifiers, isField: false);
        var returnType = ResolveTypeSyntax(decl.ReturnType, ns, usings, decl.Span);
        if (returnType is null) { _currentMethodTypeParams = null; return; }

        var method = new MethodSymbol(decl.Name, returnType, flags, type, decl.Body);

        // Dokumentation und Attribute übernehmen.
        method.Doc = decl.Doc;
        TransferAttributes(decl.Attributes, method.Attributes);

        // Generische Methode: Typparameter übernehmen ("T Max<T>(...)" -> ["T"]).
        foreach (string typparam in decl.TypeParameters)
        {
            method.TypeParameters.Add(typparam);
        }

        // Erweiterungsmethode: Der Empfänger (Klassenkopf-Parameter) wird zu
        // Parameter 0 eines statischen Calls — "liste.Wo(p)" ruft später
        // Wo(liste, p) auf. Private Methoden bleiben statische Helfer ohne
        // Empfänger (sie tauchen nicht in der Extension-Suche auf).
        bool isExtension = type.Flags.HasFlag(TypeFlags.Extension)
            && method.Flags.HasFlag(MemberFlags.Public)
            && !method.Flags.HasFlag(MemberFlags.Static);
        if (isExtension)
        {
            method.Flags |= MemberFlags.Static; // Lowering: statischer Aufruf
            var receiverType = ResolveTypeSyntax(type.Declaration!.ExtensionReceiverType!, ns, usings, decl.Span);
            if (receiverType != null)
            {
                method.Parameters.Add(new ParameterSymbol(type.Declaration!.ExtensionReceiverName!, receiverType));
            }
        }
        else if (type.Flags.HasFlag(TypeFlags.Extension) && !method.Flags.HasFlag(MemberFlags.Static))
        {
            // Private Methoden einer extension-Klasse: statische Helfer.
            method.Flags |= MemberFlags.Static;
        }

        if (!BindParameters(method, decl.Parameters, ns, usings, decl.Span))
        {
            _currentMethodTypeParams = null;
            return;
        }
        _currentMethodTypeParams = null; // Scope endet mit der Signatur
        ValidateMethodModifiers(type, method, decl.Span, hasBody: decl.Body != null);

        // Operator-Überladungen: besondere Regeln (wie in C#).
        if (method.Name.StartsWith("op_"))
        {
            if (method.Name == "op_Subtraction" && method.Parameters.Count == 1)
            {
                method.Name = "op_UnaryNegation"; // unäres Minus
            }
            if (!method.IsStatic)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2136",
                    $"Der Operator '{method.Name}' muss static sein.", decl.Span);
            }
            if (!method.Flags.HasFlag(MemberFlags.Public))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2137",
                    $"Der Operator '{method.Name}' muss public sein.", decl.Span);
            }
            if (method.ReturnType.Primitive == HelixPrimitiveKind.Void)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2138",
                    $"Der Operator '{method.Name}' braucht einen Rückgabetyp.", decl.Span);
            }
            int erwartet = method.Name is "op_UnaryNegation" or "op_LogicalNot"
                or "op_Implicit" or "op_Explicit" ? 1 : 2;
            if (method.Parameters.Count != erwartet)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2139",
                    $"Der Operator '{method.Name}' braucht {erwartet} Parameter.", decl.Span);
            }
        }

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
            Doc = decl.Doc,
        };
        TransferAttributes(decl.Attributes, ctor.Attributes);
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
        prop.Doc = decl.Doc;
        TransferAttributes(decl.Attributes, prop.Attributes);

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
                // Setter-Parameter: bei Indexern erst der Index (mit dem
                // Nutzernamen aus der Deklaration!), dann "value".
                if (isIndexer)
                {
                    method.Parameters.Add(new ParameterSymbol(decl.IndexParameters[0].Name, indexType!) { Slot = paramSlot++ });
                }
                method.Parameters.Add(new ParameterSymbol("value", propType) { Slot = paramSlot });
            }
            else if (isIndexer)
            {
                // Der Getter bekommt den Index unter dem Nutzernamen.
                method.Parameters.Add(new ParameterSymbol(decl.IndexParameters[0].Name, indexType!) { Slot = paramSlot });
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
            if (type.IsEnum || type.IsInterface) continue;

            // Interface-Implementierung prüfen: Alle Member der Interfaces
            // (inkl. geerbter) müssen in der Klasse oder Basiskette existieren.
            foreach (var iface in CollectInterfaces(type.Interfaces, new HashSet<TypeSymbol>()))
            {
                foreach (var interfaceMethod in iface.Methods)
                {
                    // Erwartete Signatur: Die Member-Typen des (generischen)
                    // Interfaces mit den Typ-Argumenten der Instanz
                    // substituieren — IEnumerable<JsonValue> erwartet also
                    // GetEnumerator mit Rückgabe IEnumerator<JsonValue>.
                    // Bei bereits substituierten Membern ist die Substitution
                    // die Identität (List<T> bleibt unverändert).
                    var map = new Dictionary<string, TypeSymbol>();
                    if (iface.GenericDefinition != null
                        && iface.GenericArguments.Count == iface.GenericDefinition.GenericParameters.Count)
                    {
                        for (int i = 0; i < iface.GenericDefinition.GenericParameters.Count; i++)
                        {
                            map[iface.GenericDefinition.GenericParameters[i].FullName] = iface.GenericArguments[i];
                        }
                    }
                    string expectedReturn = TypeSymbol.SubstituteType(interfaceMethod.ReturnType, map).FullName;
                    var expectedParams = interfaceMethod.Parameters
                        .Select(p => TypeSymbol.SubstituteType(p.Type, map).FullName).ToList();

                    bool existing = false;
                    for (TypeSymbol? t = type; t != null; t = t.BaseType)
                    {
                        if (t.Methods.Any(m => m.Name == interfaceMethod.Name
                            && m.ParamTypeRefs.SequenceEqual(expectedParams)
                            && m.ReturnType.FullName == expectedReturn))
                        {
                            existing = true;
                            break;
                        }
                    }
                    if (!existing)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2144",
                            $"'{type.FullName}' implementiert '{iface.FullName}::{interfaceMethod.Name}' nicht (erwartet: {expectedReturn} {interfaceMethod.Name}({string.Join(", ", expectedParams)})).",
                            SourceSpan.None);
                    }
                }
                foreach (var iProp in iface.Properties)
                {
                    bool existing = false;
                    for (TypeSymbol? t = type; t != null; t = t.BaseType)
                    {
                        var prop = t.Properties.FirstOrDefault(p => p.Name == iProp.Name);
                        if (prop != null
                            && (iProp.Getter == null || prop.Getter != null)
                            && (iProp.Setter == null || prop.Setter != null))
                        {
                            existing = true;
                            break;
                        }
                    }
                    if (!existing)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2145",
                            $"'{type.FullName}' implementiert die Property '{iface.FullName}::{iProp.Name}' nicht.",
                            SourceSpan.None);
                    }
                }
            }

            foreach (var method in type.Methods)
            {
                // Konstruktoren nehmen an der Überschattungsprüfung nicht teil
                // (alle Klassen haben ".ctor" – Vererbung ist dort kein Konflikt).
                if (method.IsConstructor || method.IsStaticConstructor) continue;

                // Methoden, die einen Basisklassen-Member gleichen Namens+Signatur überschatten.
                var baseCandidate = FindInBaseChain(type.BaseType, method.Name, method.ParamTypeRefs);
                if (baseCandidate != null)
                {
                    // override impliziert virtual (C#-Regel): Eine überschriebene
                    // Methode kann selbst weiter überschrieben werden.
                    bool baseIsVirtual = baseCandidate.IsVirtual || baseCandidate.IsAbstract || baseCandidate.IsOverride;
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

    /// <summary>Sammelt alle Interfaces inkl. der geerbten (zyklenfest).</summary>
    private static IEnumerable<TypeSymbol> CollectInterfaces(IEnumerable<TypeSymbol> direkte, HashSet<TypeSymbol> visited)
    {
        foreach (var iface in direkte)
        {
            if (!visited.Add(iface)) continue;
            yield return iface;
            foreach (var geerbt in CollectInterfaces(iface.Interfaces, visited)) yield return geerbt;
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

        // Shells aus unvollständigen Definitionen (Import-Reihenfolge)
        // auffüllen: Jetzt sind alle externen Member geladen.
        TypeSymbol.FillPendingInstances();

        // Snapshot der Typen: Lambdas und Mocks erzeugen während des
        // Bindens neue Typen/Methoden — die binden sich selbst direkt.
        foreach (var type in _internalTypes.ToList())
        {
            // Typparameter der Klasse im Scope halten — auch generische
            // INSTANZ-Typen im Rumpf ("List<T> ergebnis = ...") lösen ihre
            // Argumente über den Besitzer auf.
            _currentGenericOwner = type.IsGenericDefinition ? type : null;

            // Snapshot: Lambdas erzeugen versteckte Methoden im selben Typ
            // (Methods wird während des Bindens verlängert).
            foreach (var method in type.Methods.ToList())
            {
                if (method.Body is null) continue;
                BindMethodBody(type, method);
            }
        }
        _currentGenericOwner = null;
    }

    /// <summary>Ist der Rückgabetyp ein IEnumerable&lt;T&gt;/IEnumerator&lt;T&gt;?</summary>
    internal static bool IsIteratorType(TypeSymbol typ)
    {
        // Achtung: Das geschriebene "IEnumerable<T>" trifft in der Registry
        // exakt die generische DEFINITION (Roh-Instanz) — deshalb über den
        // FullName (mit/ohne Typparameter) erkennen, nicht über IsGenericInstance.
        string name = typ.FullName;
        int lt = name.IndexOf('<');
        if (lt > 0) name = name[..lt];
        return name == "System.Collections.IEnumerable" || name == "System.Collections.IEnumerator";
    }

    /// <summary>Elementtyp T eines IEnumerable&lt;T&gt;/IEnumerator&lt;T&gt;-Rückgabetyps
    /// (bei der Roh-Definition ist das der Typparameter "T").</summary>
    internal static TypeSymbol? ElementTypeOf(TypeSymbol typ)
    {
        if (typ.IsGenericInstance && typ.GenericArguments.Count > 0) return typ.GenericArguments[0];
        if (typ.GenericParameters.Count > 0) return typ.GenericParameters[0];
        return null;
    }

    private void BindMethodBody(TypeSymbol type, MethodSymbol method)
    {
        // Typparameter dieser Methode als Typen registrieren ("T" -> Typsymbol),
        // damit Rumpf-Typangaben wie "T x = ..." sie auflösen können.
        _currentMethodTypeParams = new Dictionary<string, TypeSymbol>();
        foreach (string typparam in method.TypeParameters)
        {
            _currentMethodTypeParams[typparam] = TypeSymbol.TypeParameter(typparam);
        }

        var ctx = new BindingContext
        {
            CurrentType = type,
            CurrentMethod = method,
            InIterator = IsIteratorType(method.ReturnType),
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
            // out/ref-Parameter: die Variable trägt den VALUE-Typ (die Box
            // lebt im Slot, der Emitter leitet über OutRefField).
            var paramTyp = param.Type;
            if (param.IsOutRef && param.Type.IsGenericInstance)
            {
                paramTyp = param.Type.GenericArguments[0];
            }
            ctx.DeclareLocal(new LocalSymbol(param.Name, paramTyp, param.Slot)
            {
                IsParameter = true,
                OutRefField = param.OutRefValueField,
            });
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

        // Iterator-Klassifikation im Nachlauf: Erst ein tatsächlich
        // vorhandenes yield macht die Methode zum Iterator (C#-Semantik —
        // ein IEnumerable<T>-Rückgabetyp allein genügt nicht).
        if (ctx.InIterator && ctx.HasYield)
        {
            method.IsIterator = true;
            if (ctx.IteratorReturnWithValue)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2200",
                    "Ein Iterator kann mit 'return' nur beendet werden (ohne Wert) — für Werte 'yield return' verwenden.", ctx.IteratorReturnSpan);
            }
        }

        // "Nicht alle Codepfade geben einen Wert zurück": Nicht-void-Methoden
        // müssen auf jedem Pfad enden (return/throw/endlose Schleife).
        if (!method.IsConstructor && !method.IsStaticConstructor
            && !method.IsIterator
            && method.ReturnType.Primitive != HelixPrimitiveKind.Void
            && !AlwaysExits(method.Body))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2128",
                "Nicht alle Codepfade geben einen Wert zurück.", method.Body.Span);
        }

        // Typparameter-Scope der Methode schließen.
        _currentMethodTypeParams = null;
    }

    /// <summary>
    /// Liefert true, wenn die Anweisung garantiert nie "am Ende durchfällt":
    /// return, throw, ein Block mit solcher Anweisung, ein if mit beiden
    /// Zweigen, eine endlose Schleife ohne break oder ein try, bei dem Rumpf
    /// und alle Handler garantiert weiterlaufen.
    /// </summary>
    internal static bool AlwaysExits(StatementSyntax statement)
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


    // ==================================================================
    // Mock-Erzeugung: "new Mock<T>()" erzeugt zur Kompilierzeit eine
    // Mock-Klasse __Mock_<T> (Interface: Implementierung aller Methoden;
    // Klasse: Subklasse mit Override aller virtuellen Methoden). Jeder
    // Aufruf wird im Log aufgezeichnet; Verhalten kann pro Methode
    // per Bei<M>(lambda) gesetzt werden, sonst Standardwerte.
    // ==================================================================

    private readonly Dictionary<string, TypeSymbol> _mockControllers = new();
    private int _mockCounter;

    /// <summary>Ist das ein Mock-Typname ("Mock<ISpeicher>")?</summary>
    public static bool IstMockTypName(string written)
        => written.StartsWith("Mock<") && written.EndsWith(">");

    /// <summary>
    /// Löst "Mock&lt;T&gt;" auf: liefert die generierte Mock-Klasse (Cache pro T).
    /// </summary>
    private TypeSymbol? ResolveMockType(string written, string ns, List<string> usings, SourceSpan span)
    {
        string tName = written[5..^1].Trim();
        var t = ResolveWrittenName(tName, ns, usings);
        if (t is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2041",
                $"Der Mock-Zieltyp '{tName}' wurde nicht gefunden.", span);
            return null;
        }
        return MockTypeFür(t, span);
    }

    /// <summary>Liefert die Mock-Klasse für T (erzeugt sie bei Bedarf).</summary>
    private TypeSymbol? MockTypeFür(TypeSymbol t, SourceSpan span)
    {
        if (_mockControllers.TryGetValue(t.FullName, out var existing)) return existing;

        // T validieren: Interface oder nicht-siegele, nicht-statische Klasse.
        bool isClass = !t.IsInterface;
        if (t.IsValueType || t.IsEnum || t.IsDelegateType || t.IsInterface == false && t.IsStaticClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2171",
                $"Mock<T>: '{t.FullName}' kann nicht gemockt werden (nur Interfaces und nicht-siegele Klassen).", span);
            return null;
        }
        if (isClass && t.IsSealedClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2171",
                $"Mock<T>: Die Klasse '{t.FullName}' ist sealed und kann nicht gemockt werden.", span);
            return null;
        }
        if (isClass && !t.GetMethodCandidates(".ctor").Any(m => m.Parameters.Count == 0))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2171",
                $"Mock<T>: Die Klasse '{t.FullName}' hat keinen parameterlosen Konstruktor (für Mocks erforderlich).", span);
            return null;
        }

        // Zu mockende Methoden sammeln.
        var methods = new List<MethodSymbol>();
        if (t.IsInterface)
        {
            CollectInterfaceMethods(t, methods);
        }
        else
        {
            for (TypeSymbol? k = t; k != null; k = k.BaseType)
            {
                foreach (var m in k.Methods)
                {
                    if (!m.IsVirtual && !m.IsAbstract) continue;
                    if (m.Flags.HasFlag(MemberFlags.Sealed) || m.IsStatic || m.IsConstructor) continue;
                    if (IsSpecialMethod(m)) continue;
                    methods.Add(m);
                }
            }
        }

        // Überladene Namen: die generierten Bei<M>-Member würden kollidieren.
        var names = methods.Select(m => m.Name).ToList();
        foreach (string name in names)
        {
            if (names.Count(n => n == name) > 1)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2172",
                    $"Mock<T>: '{t.FullName}' hat überladene Methoden ('{name}') — Mocks unterstützen in dieser Version keine Überladungen.",
                    span);
                return null;
            }
        }

        // Mock-Klasse aufbauen (Symbols + Syntax-Körper).
        string baseName = t.FullName[(t.FullName.LastIndexOf('.') + 1)..];
        var classInfo = new ClassDeclarationSyntax { Name = "__Mock_" + baseName, Span = SourceSpan.None };
        var typ = TypeSymbol.InternalClass("__Mock_" + baseName, "", classInfo);
        typ.Flags |= TypeFlags.Public | TypeFlags.Sealed;
        if (isClass)
        {
            typ.BaseType = t;              // Subklasse: erbt und überschreibt
        }
        else
        {
            typ.BaseType = SystemObjectClass;
            typ.Interfaces.Add(t);         // Interface wird implementiert
        }

        _internalByName[typ.FullName] = typ;
        _internalTypes.Add(typ);
        _classFile[classInfo] = ("", new List<string>());
        _mockControllers[t.FullName] = typ;

        // Log-Feld: List<string> aus der BCL (extern auflösen).
        var listenTyp = ResolveWrittenName("System.Collections.List<string>", "", new List<string>());
        var logFeld = new FieldSymbol("log", listenTyp!, MemberFlags.Private, typ);
        typ.Fields.Add(logFeld);

        // Pro Methode: Delegattyp, Handler-Feld, Implementierung, Bei<M>.
        foreach (var method in methods)
        {
            _mockCounter++;
            string delegateName = "__Delegate_" + baseName + "_" + method.Name + "_" + _mockCounter;
            var delegateType = CreateMockDelegate(delegateName, method);

            var handlerFeld = new FieldSymbol("handler" + method.Name, delegateType, MemberFlags.Private, typ);
            typ.Fields.Add(handlerFeld);

            typ.Methods.Add(CreateMockImplementation(typ, method, handlerFeld, logFeld, isClass));
            typ.Methods.Add(CreateMockSetup(typ, method.Name, delegateType, handlerFeld));
        }

        // Steuerungs-Member: Log() + Standard-Konstruktor.
        var logMethod = new MethodSymbol("Log", listenTyp!,
            MemberFlags.Public, typ, new BlockSyntax { Span = SourceSpan.None });
        logMethod.Body!.Statements.Add(
            new ReturnStatementSyntax(new IdentifierExpressionSyntax("log", SourceSpan.None), SourceSpan.None));
        logMethod.TotalLocalSlots = 1;
        typ.Methods.Add(logMethod);

        var defaultCtor = new MethodSymbol(".ctor", _voidType, MemberFlags.Public, typ, new BlockSyntax { Span = SourceSpan.None });
        // Log-Feld im Konstruktor initialisieren (VOR dem Binden,
        // damit die Anweisung gebunden wird).
        defaultCtor.Body!.Statements.Add(new ExpressionStatementSyntax(
            new AssignmentExpressionSyntax(AssignmentOperatorKind.Assign,
                new IdentifierExpressionSyntax(logFeld.Name, SourceSpan.None),
                new NewObjectExpressionSyntax(listenTyp!.FullName, SourceSpan.None),
                SourceSpan.None),
            SourceSpan.None));
        typ.Methods.Add(defaultCtor);

        // Körper binden (Implementierungen + Handler + Log + Konstruktor).
        foreach (var method in typ.Methods.ToList())
        {
            if (method.Body is null) continue;
            BindMethodBody(typ, method);
        }

        return typ;
    }

    /// <summary>Sammelt alle Methoden eines Interfaces inkl. Basis-Interfaces.</summary>
    private void CollectInterfaceMethods(TypeSymbol iface, List<MethodSymbol> target)
    {
        foreach (var m in iface.Methods)
        {
            if (IsSpecialMethod(m)) continue;
            target.Add(m);
        }
        foreach (var baseType in iface.Interfaces)
        {
            CollectInterfaceMethods(baseType, target);
        }
    }

    /// <summary>Erzeugt den Delegattyp für einen Mock-Methoden-Handler.</summary>
    private TypeSymbol CreateMockDelegate(string name, MethodSymbol method)
    {
        var decl = new ClassDeclarationSyntax { Name = name, IsDelegate = true, Span = SourceSpan.None };
        var invoke = new MethodDeclarationSyntax(
            new TypeSyntax(method.ReturnType.FullName, false, SourceSpan.None), ".invoke", null, SourceSpan.None);
        foreach (var param in method.Parameters)
        {
            invoke.Parameters.Add(new ParameterSyntax(
                new TypeSyntax(param.Type.FullName, false, SourceSpan.None), param.Name, SourceSpan.None));
        }
        decl.Members.Add(invoke);

        var typ = TypeSymbol.InternalClass(name, "", decl);
        typ.Flags |= TypeFlags.Public | TypeFlags.Sealed | TypeFlags.Delegate;
        _internalByName[typ.FullName] = typ;
        _internalTypes.Add(typ);

        // .invoke-Signatur als Symbol (benutzerdefinierte Delegates bekommen
        // dieses über DeclareClass — generierte hier direkt).
        var invokeSymbol = new MethodSymbol(".invoke", method.ReturnType,
            MemberFlags.Public | MemberFlags.Extern, typ, body: null);
        foreach (var param in method.Parameters)
        {
            invokeSymbol.Parameters.Add(new ParameterSymbol(param.Name, param.Type));
        }
        typ.Methods.Add(invokeSymbol);
        return typ;
    }

    /// <summary>
    /// Erzeugt die Mock-Implementierung einer Methode: Log-Eintrag,
    /// Handler-Aufruf (falls gesetzt), sonst Standard-Rückgabe.
    /// </summary>
    private MethodSymbol CreateMockImplementation(TypeSymbol typ, MethodSymbol method,
        FieldSymbol handlerFeld, FieldSymbol logFeld, bool isClass)
    {
        var span = SourceSpan.None;
        var flags = MemberFlags.Public | (isClass ? MemberFlags.Override : MemberFlags.None);
        var block = new BlockSyntax { Span = span };
        var impl = new MethodSymbol(method.Name, method.ReturnType, flags, typ, block);

        // Parameter übernehmen (gleiche Typen/Namen/Slots).
        int slot = 0;
        foreach (var param in method.Parameters)
        {
            impl.Parameters.Add(new ParameterSymbol(param.Name, param.Type) { Slot = slot++ });
        }

        // log.Add("Name(a, b)");
        ExpressionSyntax text = new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0',
            method.Name + "(", span);
        foreach (var param in impl.Parameters)
        {
            text = new BinaryExpressionSyntax(BinaryOperatorKind.Add, text,
                new IdentifierExpressionSyntax(param.Name, span), span);
            text = new BinaryExpressionSyntax(BinaryOperatorKind.Add, text,
                new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', ", ", span), span);
        }
        text = new BinaryExpressionSyntax(BinaryOperatorKind.Add, text,
            new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', ")", span), span);
        var addCall = new InvocationExpressionSyntax(
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax(logFeld.Name, span), "Add", span), span);
        addCall.Arguments.Add(text);
        block.Statements.Add(new ExpressionStatementSyntax(addCall, span));

        // if (beiM != null) { return beiM(a, b); }  bzw. beiM(a, b);
        var handlerZugriff = new IdentifierExpressionSyntax(handlerFeld.Name, span);
        var condition = new BinaryExpressionSyntax(BinaryOperatorKind.Ne, handlerZugriff,
            new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", span), span);
        var handlerCall = new InvocationExpressionSyntax(handlerZugriff, span);
        foreach (var param in impl.Parameters)
        {
            handlerCall.Arguments.Add(new IdentifierExpressionSyntax(param.Name, span));
        }
        StatementSyntax handlerBranch = impl.ReturnType.Primitive == HelixPrimitiveKind.Void
            ? new ExpressionStatementSyntax(handlerCall, span)
            : new ReturnStatementSyntax(handlerCall, span);
        var thenBlock = new BlockSyntax { Span = span };
        thenBlock.Statements.Add(handlerBranch);
        block.Statements.Add(new IfStatementSyntax(condition, thenBlock, null, span));

        // return <Standardwert>; (void: nichts)
        if (impl.ReturnType.Primitive != HelixPrimitiveKind.Void)
        {
            block.Statements.Add(new ReturnStatementSyntax(defaultValueExpression(impl.ReturnType, span), span));
        }

        impl.TotalLocalSlots = impl.Parameters.Count + 1; // this + Parameter
        return impl;
    }

    /// <summary>Standardwert-Ausdruck für einen Typ (null/0/false/new T()).</summary>
    private ExpressionSyntax defaultValueExpression(TypeSymbol typ, SourceSpan span)
    {
        switch (typ.Primitive)
        {
            case HelixPrimitiveKind.Int or HelixPrimitiveKind.Byte:
                return new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", span);
            case HelixPrimitiveKind.Long:
                return new LiteralExpressionSyntax(LiteralKind.Long, 0, 0, '\0', "", span);
            case HelixPrimitiveKind.Double:
                return new LiteralExpressionSyntax(LiteralKind.Double, 0, 0, '\0', "", span);
            case HelixPrimitiveKind.Char:
                return new LiteralExpressionSyntax(LiteralKind.Char, 0, 0, '\0', "", span);
            case HelixPrimitiveKind.Bool:
                return new LiteralExpressionSyntax(LiteralKind.False, 0, 0, '\0', "", span);
            case HelixPrimitiveKind.String:
            case HelixPrimitiveKind.Object:
                return new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", span);
        }
        if (typ.IsArray || typ.IsClass || typ.IsInterface || typ.IsDelegateType)
        {
            return new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", span);
        }
        if (typ.IsEnum)
        {
            return new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", span);
        }
        // Struct: parameterloser Konstruktor.
        return new NewObjectExpressionSyntax(typ.FullName, span);
    }

    /// <summary>Erzeugt das Bei&lt;M&gt;-Setup-Member (Handler-Feld setzen).</summary>
    private MethodSymbol CreateMockSetup(TypeSymbol typ, string methodName, TypeSymbol delegateType, FieldSymbol handlerFeld)
    {
        var span = SourceSpan.None;
        var block = new BlockSyntax { Span = span };
        var method = new MethodSymbol("Setup" + methodName, _voidType, MemberFlags.Public, typ, block);
        var param = new ParameterSymbol("handler", delegateType) { Slot = 0 };
        method.Parameters.Add(param);

        // this.beiM = handler;  (Feldzuweisung über Identifier)
        block.Statements.Add(new ExpressionStatementSyntax(
            new AssignmentExpressionSyntax(AssignmentOperatorKind.Assign,
                new IdentifierExpressionSyntax(handlerFeld.Name, span),
                new IdentifierExpressionSyntax("handler", span),
                span),
            span));
        method.TotalLocalSlots = 2; // this + handler
        return method;
    }

    // ==================================================================
    // Closures: erfassende Lambdas. Die erfassten Variablen werden in
    // eine Display-Klasse (__Closure_N) gehoben; die versteckten Lambda-
    // Methoden sind Instanz-Methoden darauf, der Delegat haelt die
    // Display-Instanz als Target. Mutationen bleiben sichtbar.
    // ==================================================================

    private int _closureCounter;

    /// <summary>
    /// Liefert die Display-Klasse der Methode (erzeugt sie bei Bedarf):
    /// __Closure_N hält die erfassten Variablen als Felder; die versteckten
    /// Lambda-Methoden sind Instanz-Methoden darauf.
    /// </summary>
    public TypeSymbol EnsureClosure(MethodSymbol method)
    {
        if (method.ClosureType != null) return method.ClosureType;
        _closureCounter++;
        string name = "__Closure_" + _closureCounter;
        var decl = new ClassDeclarationSyntax { Name = name, Span = SourceSpan.None };
        var typ = TypeSymbol.InternalClass(name, "", decl);
        // Typ-qualifizierte Identität ("Demo.Program.__Closure_1"): Jede
        // Kompilierung nummeriert ab 1 — der Präfix des besitzenden Typs
        // verhindert Kollisionen zwischen Bibliothek und Anwendung. Generics-
        // Klammern werden ersetzt ("...EnumerableExtensions_T_.__Closure_1"),
        // damit die Laufzeit den Namen nicht als generische Instanz liest.
        typ.FullName = (method.Owner?.FullName ?? name).Replace('<', '_').Replace('>', '_') + "." + name;
        typ.Flags |= TypeFlags.Public | TypeFlags.Sealed;
        typ.IsClosureClass = true;
        typ.BaseType = SystemObjectClass;
        _internalByName[typ.FullName] = typ;
        _internalTypes.Add(typ);
        _classFile[decl] = ("", new List<string>());
        method.ClosureType = typ;

        // Parameterloser Konstruktor (NewObj im Prolog der Methode).
        var ctor = new MethodSymbol(".ctor", _voidType, MemberFlags.Public, typ, new BlockSyntax { Span = SourceSpan.None });
        typ.Methods.Add(ctor);
        BindMethodBody(typ, ctor);
        return typ;
    }

    /// <summary>
    /// Hebt eine Variable in die Display-Klasse: Feld anlegen, beide Symbole
    /// verdrahten (Original + Lambda-Referenz).
    /// </summary>
    public FieldSymbol CaptureVariable(TypeSymbol display, MethodSymbol besitzer, LocalSymbol lokal)
    {
        if (lokal.CapturedField != null) return lokal.CapturedField;
        var field = new FieldSymbol(lokal.Name + "_" + lokal.Slot, lokal.Type, MemberFlags.Public, display);
        display.Fields.Add(field);
        lokal.CapturedField = field;
        // Parameter leben zur Laufzeit in Slots (vom Aufrufer belegt): die
        // Display-Kopie wird im Prolog der Methode befüllt, die den Slot
        // besitzt (bei verschachtelten Lambdas NICHT der Bindungskontext).
        var copyTarget = lokal.OwnerMethod ?? besitzer;
        if (lokal.IsParameter && lokal.Slot >= 0)
        {
            copyTarget.ClosureFieldCopies.Add((field, lokal.Slot));
        }
        return field;
    }

    /// <summary>Hebt this des umgebenden Kontexts in die Display-Klasse.</summary>
    public FieldSymbol CaptureThis(MethodSymbol method, TypeSymbol umgebungsTyp)
    {
        var display = EnsureClosure(method);
        var existing = display.Fields.FirstOrDefault(f => f.Name == "this0");
        if (existing != null) return existing;
        var field = new FieldSymbol("this0", umgebungsTyp, MemberFlags.Public, display);
        display.Fields.Add(field);
        // Der this der besitzenden Methode wird im Prolog in die
        // Display-Instanz kopiert (Slot 0 = this der besitzenden Methode).
        method.ClosureFieldCopies.Add((field, 0));
        return field;
    }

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

    /// <summary>
    /// Löst eine generische Instanz wie "List<int>" auf: Basisname im
    /// Namespace-Walk in _genericDefinitions suchen, Argumente rekursiv
    /// auflösen, Instanz erzeugen (gecacht).
    /// </summary>
    private TypeSymbol? ResolveGenericInstance(string written, string ns, List<string> usings)
    {
        int lt = written.IndexOf('<');
        string baseName = written[..lt];
        string argsText = written[(lt + 1)..^1];

        // Bereits instanziiert (vollständiger Name mit Namespace)?
        var parts0 = ns.Length == 0 ? Array.Empty<string>() : ns.Split('.');
        for (int i = parts0.Length; i >= 0; i--)
        {
            string candidate = i == 0 ? written : string.Join(".", parts0.Take(i)) + "." + written;
            if (_internalByName.TryGetValue(candidate, out var c)) return c;
        }

        // Definition suchen (intern und extern) — aritätsbewusst: Varianten
        // desselben Basis-Namens ("Func<TResult>", "Func<T1, T2, TResult>")
        // teilen sich einen Registry-Schlüssel; ein Aritätmismatch darf die
        // Suche NICHT beenden, sonst fällt die Seitenast-Suche nie an.
        TypeSymbol? definition = null;
        int targetArity = SplitGenericArgs(argsText).Count;
        for (int i = parts0.Length; i >= 0; i--)
        {
            string candidate = i == 0 ? baseName : string.Join(".", parts0.Take(i)) + "." + baseName;
            if (_genericDefinitions.TryGetValue(candidate, out var def)
                && def.GenericParameters.Count == targetArity)
            {
                definition = def;
                break;
            }
        }
        if (definition == null)
        {
            foreach (string u in usings)
            {
                if (_genericDefinitions.TryGetValue(u + "." + baseName, out var def)
                    && def.GenericParameters.Count == targetArity)
                {
                    definition = def;
                    break;
                }
            }
        }
        if (definition == null)
        {
            // Seitenäste + Varianten: "System.Linq" -> "System.Collections.List"
            // liegt nicht auf dem Aufwärtsweg; Func gibt es in mehreren
            // Stelligkeiten. Suche über die registrierten Vollnamen (mit
            // <Typparametern>) — wie beim externen Pfad.
            var candidateArgs = SplitGenericArgs(argsText);
            foreach (var kv in _internalByName)
            {
                int defLt = kv.Key.IndexOf('<');
                if (defLt <= 0) continue;
                string baseType = kv.Key[..defLt];
                if ((baseType == baseName || baseType.EndsWith("." + baseName, StringComparison.Ordinal))
                    && kv.Value.IsGenericDefinition
                    && kv.Value.GenericParameters.Count == candidateArgs.Count)
                {
                    definition = kv.Value;
                    break;
                }
            }
        }
        if (definition == null)
        {
            // Externe Archive: direkt über _externalByName suchen (das enthält
            // generische Definitionen unter ihrem vollen Namen mit <T>).
            // Mehrere Varianten mit gleichem Basisnamen sind möglich
            // (Func<TResult>, Func<T, TResult>, Func<T1, T2, TResult>) —
            // die richtige hat so viele Typparameter wie angegebene Argumente.
            var argStringsVorab = SplitGenericArgs(argsText);
            foreach (var kv in _externalByName)
            {
                int extLt = kv.Key.IndexOf('<');
                if (extLt <= 0) continue;
                string extBase = kv.Key[..extLt];
                if (extBase == baseName || extBase.EndsWith("." + baseName))
                {
                    if (kv.Value.IsGenericDefinition
                        && kv.Value.GenericParameters.Count == argStringsVorab.Count)
                    {
                        definition = kv.Value;
                        break;
                    }
                }
            }
        }
        if (definition is null || !definition.IsGenericDefinition)
        {
            if (System.Environment.GetEnvironmentVariable("HELIX_TRACE_EXT") != null)
            {
                var keys = _genericDefinitions.Keys.Where(k => k.Contains("OutRef")).Take(5);
                System.Console.Error.WriteLine($"[TRACE-G] Def fehlt: {written} ns={ns} keys=[{string.Join("|", keys)}] defBasis={baseName}");
            }
            return null;
        }

        // Argumente auflösen (kommagetrennt, Klammer-Tiefe beachten).
        var argStrings = SplitGenericArgs(argsText);
        if (argStrings.Count != definition.GenericParameters.Count) return null;
        var args = new List<TypeSymbol>();
        foreach (string argText in argStrings)
        {
            var arg = ResolveWrittenName(argText.Trim(), ns, usings);
            if (arg is null) return null;
            args.Add(arg);
        }

        // Instanz erzeugen (gecacht) und unter vollem Namen registrieren.
        string baseWithoutSuffix = definition.FullName[..definition.FullName.IndexOf('<')];
        string instanceName = baseWithoutSuffix + "<" + string.Join(", ", args.Select(a => a.FullName)) + ">";
        if (_genericInstances.TryGetValue(instanceName, out var cached)) return cached;
        var instance = TypeSymbol.GenericInstance(definition, args);
        _genericInstances[instanceName] = instance;
        // Die Definition behält ihren Platz: Eine Instanz mit Typparameter-
        // Argumenten trägt denselben Namen ("List<T>" mit T als Typparameter)
        // und dürfte die Definition nicht verdrängen — sonst scheitern
        // spätere Auflösungen aus fremden Namespaces am Seitenast-Pfad.
        if (!_internalByName.ContainsKey(instanceName))
        {
            _internalByName[instanceName] = instance;
        }

        // Externe Instanzen (z. B. List<int> aus der BCL) werden NICHT in das
        // App-Archiv emittiert – die Runtime instanziiert sie aus der
        // Definition im BCL-Archiv (String-Substitution der Typ-Refs).
        if (!definition.IsExternal)
        {
            _genericInstances[instanceName] = instance;
        }
        return instance;
    }

    private static List<string> SplitGenericArgs(string text)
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

    /// <summary>Löst einen geschriebenen Namen im Kontext von Namespace/usings auf.</summary>
    /// <summary>Typparameter der gerade gebundenen generischen Methode (Name -> Typsymbol).</summary>
    private Dictionary<string, TypeSymbol>? _currentMethodTypeParams;

    public TypeSymbol? ResolveWrittenName(string written, string ns, List<string> usings)
    {
        // Generische Instanz: "List<int>" -> Definition + Typargumente.
        if (written.Contains('<'))
        {
            var instance = ResolveGenericInstance(written, ns, usings);
            if (instance != null) return instance;
        }

        // Mock<T>: compiler-generierte Mock-Klasse (nur in Tests instanziierbar).
        if (IstMockTypName(written))
        {
            return ResolveMockType(written, ns, usings, SourceSpan.None);
        }

        // Typparameter der gerade gebundenen generischen Methode ("T", "T[]").
        if (_currentMethodTypeParams != null)
        {
            string kern = written.EndsWith("[]") ? written[..^2] : written;
            if (_currentMethodTypeParams.TryGetValue(kern, out var methodTypeParam))
            {
                return written.EndsWith("[]") ? TypeSymbol.ArrayType(written, methodTypeParam) : methodTypeParam;
            }
        }

        // Typparameter der gerade verarbeiteten generischen Klasse.
        if (_currentGenericOwner?.IsGenericDefinition == true)
        {
            string kern = written.EndsWith("[]") ? written[..^2] : written;
            var tp = _currentGenericOwner.GenericParameters.FirstOrDefault(p => p.FullName == kern);
            if (tp != null)
            {
                return written.EndsWith("[]") ? TypeSymbol.ArrayType(written, tp) : tp;
            }
        }

        // Arrays mit Klassennamen: "Ding[]" -> Elementtyp im Namespace-Kontext
        // auflösen (Primitives/qualifizierte Namen erledigt TryResolveTypeName).
        if (written.EndsWith("[]", StringComparison.Ordinal))
        {
            var elem = ResolveWrittenName(written[..^2], ns, usings);
            if (elem != null && elem.Primitive != HelixPrimitiveKind.Void)
            {
                // FullName des Elements (wie bei der Array-Erzeugung), damit
                // Zuweisungen ("Ding[] x = new Ding[] {...}") typgleich sind.
                return TypeSymbol.ArrayType(elem.FullName + "[]", elem);
            }
            return null;
        }

        var direct = TryResolveTypeName(written);
        if (direct != null && (!written.Contains('.') || true)) return direct;

        // Einfacher Name: im Namespace-Aufwärtsweg suchen.
        if (!written.Contains('.'))
        {
            var parts = ns.Length == 0 ? Array.Empty<string>() : ns.Split('.');
            for (int i = parts.Length; i >= 0; i--)
            {
                string candidate = i == 0 ? written : string.Join(".", parts.Take(i)) + "." + written;
                if (_internalByName.TryGetValue(candidate, out var t)) return WithPrimitiveAlias(t);
                if (_externalByName.TryGetValue(candidate, out var e)) return WithPrimitiveAlias(e);
            }
            foreach (string u in usings)
            {
                string candidate = u + "." + written;
                if (_internalByName.TryGetValue(candidate, out var t)) return WithPrimitiveAlias(t);
                if (_externalByName.TryGetValue(candidate, out var e)) return WithPrimitiveAlias(e);
            }
        }
        return null;
    }

    /// <summary>Aktuell deklarierte generische Klasse (für Typparameter-Auflösung).</summary>
    private TypeSymbol? _currentGenericOwner;

    /// <summary>Löst eine geschriebene Typangabe auf (für den ExpressionBinder öffentlich).</summary>
    public TypeSymbol? ResolveTypeSyntax(TypeSyntax type, string ns, List<string> usings, SourceSpan span)
    {
        string written = type.WrittenName;

        // Nullable-Annotation ("?-Suffix"): nur für Referenz-Typen. Wertetypen
        // (Primitives, structs) werden abgelehnt — "?" ist bei ihnen in dieser
        // Version kein eigener Typ.
        if (type.IsNullable)
        {
            var aufgeloest = TryResolveTypeName(written);
            bool isValueType = aufgeloest != null
                && ((aufgeloest.Primitive != HelixPrimitiveKind.None
                    && aufgeloest.Primitive != HelixPrimitiveKind.Object
                    && aufgeloest.Primitive != HelixPrimitiveKind.String)
                    || aufgeloest.Flags.HasFlag(Helix.Common.TypeFlags.Struct));
            if (isValueType)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2192",
                    $"Die Nullable-Annotation '?' ist nur für Referenz-Typen erlaubt, nicht für '{written}'.",
                    span);
                return null;
            }
        }

        // Typparameter der gerade gebundenen generischen Methode ("T", "T[]").
        if (_currentMethodTypeParams != null)
        {
            string kern = written.EndsWith("[]") ? written[..^2] : written;
            if (_currentMethodTypeParams.TryGetValue(kern, out var methodTypeParam))
            {
                return written.EndsWith("[]") ? TypeSymbol.ArrayType(written, methodTypeParam) : methodTypeParam;
            }
        }

        // Typparameter der gerade deklarierten generischen Klasse ("T", "T[]").
        if (_currentGenericOwner?.IsGenericDefinition == true)
        {
            string kern = written.EndsWith("[]") ? written[..^2] : written;
            var tp = _currentGenericOwner.GenericParameters.FirstOrDefault(p => p.FullName == kern);
            if (tp != null)
            {
                return written.EndsWith("[]") ? TypeSymbol.ArrayType(written, tp) : tp;
            }
        }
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
                case HelixTokenKind.TestKw: flags |= MemberFlags.Test; break;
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
        for (int i = 0; i < parameters.Count; i++)
        {
            var paramSyntax = parameters[i];
            var paramType = ResolveTypeSyntax(paramSyntax.Type, ns, usings, paramSyntax.Span);
            if (paramType is null) return false;
            if (paramType.Primitive == HelixPrimitiveKind.Void)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2042",
                    $"Parameter können nicht vom Typ 'void' sein.", paramSyntax.Span);
                return false;
            }

            ParameterSymbol symbol;
            if (paramSyntax.IsOut || paramSyntax.IsRef)
            {
                // out/ref-Parameter: OutRef<T>-Box (das Desugaring — die VM
                // bleibt unberührt). Die Body-Zugriffe laufen über das
                // Value-Feld der Box.
                var outRefDef = ResolveWrittenName("System.OutRef<" + paramType.FullName + ">", ns, usings);
                if (outRefDef is null)
                {
                    if (System.Environment.GetEnvironmentVariable("HELIX_TRACE_EXT") != null)
                    {
                        System.Console.Error.WriteLine($"[TRACE-O] Resolve 'System.OutRef<{paramType.FullName}>' fehlgeschlagen (ns={ns}, usings=[{string.Join(",", usings)}])");
                    }
                    _diag.Add(DiagnosticSeverity.Error, "HX2194",
                        "out/ref-Parameter brauchen die BCL-Klasse 'System.OutRef<T>' (BCL neu bauen).",
                        paramSyntax.Span);
                    return false;
                }
                symbol = new ParameterSymbol(paramSyntax.Name, outRefDef)
                {
                    IsOutRef = true,
                    OutRefValueField = outRefDef.Fields.FirstOrDefault(f => f.Name == "value"),
                };
            }
            else
            {
                symbol = new ParameterSymbol(paramSyntax.Name, paramType);
            }

            // params: nur der letzte Parameter, Typ muss ein Array sein.
            if (paramSyntax.IsParams)
            {
                if (i != parameters.Count - 1)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2140",
                        "'params' ist nur beim letzten Parameter erlaubt.", paramSyntax.Span);
                }
                else if (!paramType.IsArray)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2141",
                        "Der params-Parameter muss ein Array-Typ sein (z. B. 'params int[] werte').", paramSyntax.Span);
                }
                else
                {
                    method.IsParams = true;
                    method.Flags |= MemberFlags.Params;
                }
            }

            // Optionaler Parameter: nur Literale als Default (v1).
            if (paramSyntax.DefaultValue != null)
            {
                if (paramSyntax.DefaultValue is LiteralExpressionSyntax literal
                    && literal.Kind is LiteralKind.Int or LiteralKind.Double or LiteralKind.Char
                       or LiteralKind.String or LiteralKind.True or LiteralKind.False or LiteralKind.Null)
                {
                    symbol.DefaultValue = literal;
                }
                else
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2142",
                        "Der Default-Wert eines optionalen Parameters muss ein Literal sein.", paramSyntax.Span);
                }
            }

            method.Parameters.Add(symbol);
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
