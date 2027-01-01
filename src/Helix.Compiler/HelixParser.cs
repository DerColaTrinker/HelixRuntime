namespace Helix.Compiler;

/// <summary>
/// Der Parser baut aus der Tokenfolge des Lexers den Abstrakten Syntaxbaum
/// (AST). Technik: rekursiver Abstieg mit Rangfolge-Stufen für Ausdrücke
/// (Assignment -> Ternär -> || -> && -> Gleichheit -> Relation -> Addition
/// -> Multiplikation -> Unär -> Postfix -> Primär).
///
/// Der Parser meldet Syntaxfehler als Diagnosen und versucht weiterzulesen
/// (Fehlerbehandlung), damit pro Lauf möglichst viele Fehler sichtbar sind.
/// </summary>
public sealed class HelixParser
{
    private readonly SourceText _source;
    private readonly DiagnosticBag _diagnostics;
    private readonly List<HelixToken> _tokens;
    private int _index;

    /// <summary>Gesammelte ///-Zeilen, die an die NÄCHSTE Deklaration hängen.</summary>
    private readonly List<string> _pendingDoc = new();

    public HelixParser(SourceText source, DiagnosticBag diagnostics)
    {
        _source = source;
        _diagnostics = diagnostics;
        _tokens = new HelixLexer(source, diagnostics).Tokenize();
    }

    /// <summary>Parst eine komplette Datei.</summary>
    public CompilationUnitSyntax ParseCompilationUnit()
    {
        var unit = new CompilationUnitSyntax();

        while (Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            if (Current.Kind == HelixTokenKind.UsingKw)
            {
                unit.Usings.Add(ParseUsing());
            }
            else if (Current.Kind == HelixTokenKind.NamespaceKw)
            {
                var ns = ParseNamespace();
                if (ns.IsFileScoped)
                {
                    // Dateiweiter Namespace: alle folgenden Klassen gehören dazu.
                    ParseTopLevelMembers(ns);
                    break;
                }
                unit.Namespaces.Add(ns);
            }
            else
            {
                ParseTopLevelMember(unit);
            }
        }

        return unit;
    }

    /// <summary>
    /// Prüft per Lookahead, ob hier ein Lambda beginnt:
    /// "( ... ) =>" — Klammerpaar finden, dann muss der Pfeil folgen.
    /// </summary>
    private bool IstLambdaStart()
    {
        int offset = 0;
        if (Peek(offset).Kind != HelixTokenKind.LParen) return false;
        int depth = 0;
        while (true)
        {
            var kind = Peek(offset).Kind;
            if (kind == HelixTokenKind.LParen) depth++;
            else if (kind == HelixTokenKind.RParen)
            {
                depth--;
                if (depth == 0) { offset++; break; }
            }
            else if (kind == HelixTokenKind.EndOfFile) return false;
            offset++;
        }
        return Peek(offset).Kind == HelixTokenKind.Arrow;
    }

    /// <summary>Parst ein Lambda mit Parameterliste: "(int a, b) => ...".</summary>
    private ExpressionSyntax ParseLambda()
    {
        var start = Current;
        var lambda = new LambdaExpressionSyntax(Span(start));
        Advance(); // (
        while (Current.Kind != HelixTokenKind.RParen && Current.Kind != HelixTokenKind.EndOfFile)
        {
            // Ein Parameter: optional "Typ" + Name — Segment bis Komma/Klammer
            // lesen und anhand der Tokenzahl entscheiden.
            var segment = new List<HelixToken>();
            while (Current.Kind != HelixTokenKind.Comma && Current.Kind != HelixTokenKind.RParen
                   && Current.Kind != HelixTokenKind.EndOfFile)
            {
                segment.Add(Advance());
            }
            if (segment.Count == 0)
            {
                Error("Lambda-Parametername erwartet.", Span(start));
                break;
            }
            if (segment.Count == 1)
            {
                // "x" — typinferiert.
                lambda.Parameters.Add(new LambdaParameterSyntax(segment[0].Text, segment[0].Span));
            }
            else
            {
                // "int x" bzw. "int[] x" — Typ + Name.
                var nameToken = segment[^1];
                var typToken = segment[0];
                string typName = typToken.Text;
                if (segment.Count >= 3 && segment[1].Kind == HelixTokenKind.LBracket)
                {
                    typName += "[]"; // "int[] x"
                }
                lambda.Parameters.Add(new LambdaParameterSyntax(nameToken.Text, nameToken.Span)
                {
                    TypeName = typName,
                });
            }
            if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
            break;
        }
        Expect(HelixTokenKind.RParen);
        Expect(HelixTokenKind.Arrow);
        ParseLambdaBody(lambda);
        return lambda;
    }

    /// <summary>Parst den Lambda-Körper: Block oder Ausdruck.</summary>
    private void ParseLambdaBody(LambdaExpressionSyntax lambda)
    {
        if (Current.Kind == HelixTokenKind.LBrace)
        {
            lambda.BlockBody = ParseBlock();
        }
        else
        {
            lambda.ExpressionBody = ParseExpression();
        }
    }

    /// <summary>
    /// Liefert die gesammelten ///-Zeilen als zusammengefassten Text
    /// (Zeilen mit \n verbunden) und leert die Sammlung.
    /// </summary>
    private string TakeDoc()
    {
        if (_pendingDoc.Count == 0) return "";
        string text = string.Join("\n", _pendingDoc);
        _pendingDoc.Clear();
        return text;
    }

    /// <summary>
    /// Parst Attribut-Sektionen: "[Test]", "[Ignore(\"Grund\")]", auch
    /// mehrere kommasepariert in einer Klammer und mehrere Sektionen hintereinander.
    /// </summary>
    private void ParseAttributeSections(List<AttributeSyntax> target)
    {
        while (Current.Kind == HelixTokenKind.LBracket)
        {
            Advance();
            while (true)
            {
                var nameToken = ExpectIdentifier("Attributname");
                var attribut = new AttributeSyntax(nameToken.Text, nameToken.Span);
                if (Current.Kind == HelixTokenKind.LParen)
                {
                    Advance();
                    if (Current.Kind != HelixTokenKind.RParen)
                    {
                        attribut.Value = ParseExpression();
                    }
                    Expect(HelixTokenKind.RParen);
                }
                target.Add(attribut);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.RBracket);
        }
    }

    /// <summary>Überspringt Attribut-Sektionen ab einem Token-Offset (Lookahead).</summary>
    private int SkipAttributeSections(int offset)
    {
        while (Peek(offset).Kind == HelixTokenKind.LBracket)
        {
            int depth = 0;
            while (true)
            {
                var k = Peek(offset).Kind;
                if (k == HelixTokenKind.LBracket) depth++;
                else if (k == HelixTokenKind.RBracket)
                {
                    depth--;
                    if (depth == 0) { offset++; break; }
                }
                else if (k == HelixTokenKind.EndOfFile) return offset;
                offset++;
            }
        }
        return offset;
    }

    /// <summary>
    /// Prüft per Lookahead, ob hier eine Typargumentliste steht:
    /// "&lt; Typ (, Typ)* &gt; (" – z. B. "Max&lt;int&gt;(1, 2)".
    /// Unterscheidet damit Aufrufe von Vergleichen ("a &lt; b").
    /// </summary>
    private bool IsTypeArgumentList()
    {
        int gesichert = _index;
        int diagCount = _diagnostics.Items.Count;
        try
        {
            Advance(); // <
            if (Current.Kind != HelixTokenKind.Identifier && !Current.IsPrimitiveTypeKeyword) return false;
            ParseTypeSyntax();
            while (Current.Kind == HelixTokenKind.Comma)
            {
                Advance();
                if (Current.Kind != HelixTokenKind.Identifier && !Current.IsPrimitiveTypeKeyword) return false;
                ParseTypeSyntax();
            }
            if (Current.Kind != HelixTokenKind.Gt) return false;
            Advance();
            return Current.Kind == HelixTokenKind.LParen;
        }
        finally
        {
            _index = gesichert; // Backtracking: Parserstand restaurieren
            // Beim Scheitern erzeugte Diagnosen verwerfen (Lookahead darf nichts melden).
            if (_diagnostics.Items.Count > diagCount) _diagnostics.RemoveFrom(diagCount);
        }
    }

    /// <summary>Parst einen einzelnen Ausdruck (für den Debugger-"print").</summary>
    public ExpressionSyntax ParseExpressionForDebug()
    {
        var expr = ParseExpression();
        return expr;
    }

    /// <summary>
    /// Parst einen interpolierten String $"Text {expression} mehr" und baut ihn
    /// als Verkettung aus String-Literalen und Teilausdrücken auf:
    ///   $"a {x} b"  ->  ("a" + x + " b")
    /// Die Konvertierung nicht-stringlicher Werte übernimmt die bestehende
    /// Verkettungslogik (VM ruft ValueToStringForConcat auf).
    /// </summary>
    private ExpressionSyntax ParseInterpolatedString()
    {
        var start = Current;
        var parts = Current.InterpolatedParts!;
        Advance();

        ExpressionSyntax? result = null;
        foreach (var part in parts)
        {
            ExpressionSyntax stueck;
            if (part.IsExpression)
            {
                // Teilausdruck mit eigenem Parser parsen.
                var subDiag = new DiagnosticBag();
                var subParser = new HelixParser(new SourceText(start.Span.File, part.Text), subDiag);
                stueck = subParser.ParseExpressionForDebug();
                foreach (var message in subDiag.Items)
                {
                    _diagnostics.Add(message.Severity, message.Code, message.Message, start.Span);
                }
            }
            else
            {
                stueck = new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', part.Text, start.Span);
            }

            result = result == null
                ? stueck
                : new BinaryExpressionSyntax(BinaryOperatorKind.Add, result, stueck, start.Span);
        }

        // Leerer interpolierter String: $"" -> "".
        return result ?? new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', "", Span(start));
    }

    // ------------------------------------------------------------------
    // Namespace und Typen
    // ------------------------------------------------------------------

    private UsingDirectiveSyntax ParseUsing()
    {
        var start = Current;
        Expect(HelixTokenKind.UsingKw);
        string name = ParseDottedName("Namespace-Name");
        Expect(HelixTokenKind.Semicolon);
        return new UsingDirectiveSyntax(name, Span(start));
    }

    private NamespaceDeclarationSyntax ParseNamespace()
    {
        var start = Current;
        Expect(HelixTokenKind.NamespaceKw);
        string name = ParseDottedName("Namespace-Name");

        var ns = new NamespaceDeclarationSyntax(name, Span(start));

        if (Current.Kind == HelixTokenKind.Semicolon)
        {
            Advance();
            ns.IsFileScoped = true;
            return ns;
        }

        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            ParseTopLevelMember(ns);
        }
        Expect(HelixTokenKind.RBrace);
        return ns;
    }

    /// <summary>Liest Klassen/Namespaces in eine oberste Ebene (Unit oder dateiweiter Namespace).</summary>
    private void ParseTopLevelMembers(NamespaceDeclarationSyntax ns)
    {
        while (Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            ParseTopLevelMember(ns);
        }
    }

    private void ParseTopLevelMember(CompilationUnitSyntax unit)
    {
        if (Current.Kind == HelixTokenKind.DocComment)
        {
            _pendingDoc.Add(Current.StringValue);
            Advance();
            return;
        }
        if (Current.Kind == HelixTokenKind.NamespaceKw)
        {
            unit.Namespaces.Add(ParseNamespace());
            return;
        }
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var topDoc = TakeDoc();
        if (IsEnumDeclaration())
        {
            var e = ParseEnum();
            e.Doc = topDoc;
            e.Attributes.AddRange(attributeList);
            unit.Enums.Add(e);
            return;
        }
        if (IsInterfaceDeclaration())
        {
            var i = ParseInterface();
            i.Doc = topDoc;
            i.Attributes.AddRange(attributeList);
            unit.Interfaces.Add(i);
            return;
        }
        if (IsStructDeclaration())
        {
            var st = ParseStruct();
            st.Doc = topDoc;
            st.Attributes.AddRange(attributeList);
            unit.Classes.Add(st);
            return;
        }
        if (IsDelegateDeclaration())
        {
            var d = ParseDelegate();
            d.Doc = topDoc;
            d.Attributes.AddRange(attributeList);
            unit.Classes.Add(d);
            return;
        }
        var classInfo = ParseClass();
        classInfo.Doc = topDoc;
        classInfo.Attributes.AddRange(attributeList);
        unit.Classes.Add(classInfo);
    }

    /// <summary>Steht hier eine delegate-Deklaration?</summary>
    private bool IsDelegateDeclaration()
    {
        int offset = SkipAttributeSections(0);
        while (IsModifier(Peek(offset).Kind)) offset++;
        return Peek(offset).Kind == HelixTokenKind.DelegateKw;
    }

    /// <summary>
    /// Parst eine delegate-Deklaration und bildet sie als Klasse mit einer
    /// einzigen Signatur-Methode ".invoke" ab:
    ///   "delegate int Vergleich(int a, int b)"
    ///   -> Klasse "Vergleich" (TypeFlags.Delegate) mit Methode ".invoke".
    /// </summary>
    private ClassDeclarationSyntax ParseDelegate()
    {
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var delegateDoc = TakeDoc();
        var start = Current;
        var decl = new ClassDeclarationSyntax();
        decl.Span = Span(start);
        var modifiers = new List<HelixToken>();
        ParseModifiers(modifiers);

        Expect(HelixTokenKind.DelegateKw);
        var returnType = ParseTypeSyntax();
        string name = ExpectIdentifier("Delegatname").Text;
        decl.Name = name;
        decl.IsDelegate = true;

        // Generische Delegaten: "delegate void Action<T>(T obj);".
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            while (true)
            {
                decl.TypeParameters.Add(ExpectIdentifier("Typparametername").Text);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        var invoke = new MethodDeclarationSyntax(returnType, ".invoke", null, Span(start));
        ParseParameters(invoke.Parameters);
        Expect(HelixTokenKind.Semicolon);

        decl.Members.Add(invoke);
        return decl;
    }

    /// <summary>Steht hier eine interface-Deklaration?</summary>
    private bool IsInterfaceDeclaration()
    {
        int offset = SkipAttributeSections(0);
        while (IsModifier(Peek(offset).Kind)) offset++;
        return Peek(offset).Kind == HelixTokenKind.InterfaceKw;
    }

    private InterfaceDeclarationSyntax ParseInterface()
    {
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var interfaceDoc = TakeDoc();
        var start = Current;
        var decl = new InterfaceDeclarationSyntax(Span(start));
        var modifier = new List<HelixToken>();
        ParseModifiers(modifier);
        decl.IsPublic = modifier.Any(m => m.Kind == HelixTokenKind.PublicKw);
        Expect(HelixTokenKind.InterfaceKw);
        decl.Name = ExpectIdentifier("Interfacename").Text;

        // Typparameter: "interface IEnumerable<T>".
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            while (true)
            {
                decl.TypeParameters.Add(ExpectIdentifier("Typparametername").Text);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        if (Current.Kind == HelixTokenKind.Colon)
        {
            Advance();
            decl.BaseInterfaceNames.Add(ParseTypeSyntax().WrittenName);
            while (Current.Kind == HelixTokenKind.Comma)
            {
                Advance();
                decl.BaseInterfaceNames.Add(ParseTypeSyntax().WrittenName);
            }
        }

        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            var memberStart = Current;
            var modifiers = new List<HelixToken>();
            ParseModifiers(modifiers);
            var type = ParseTypeSyntax();
            var nameToken = ExpectIdentifier("Membername");

            if (Current.Kind == HelixTokenKind.LParen)
            {
                var method = ParseMethodRest(type, nameToken, memberStart);
                if (method.Body != null)
                {
                    Error("Interface-Methoden haben keinen Rumpf (nur ';').", method.Body.Span);
                }
                method.Doc = TakeDoc();
                method.Modifiers.AddRange(modifiers);
                decl.Methods.Add(method);
            }
            else if (Current.Kind == HelixTokenKind.LBrace)
            {
                var prop = ParsePropertyRest(type, nameToken, memberStart);
                prop.Modifiers.AddRange(modifiers);
                // Accessoren dürfen keinen Rumpf haben.
                foreach (var acc in prop.Accessors)
                {
                    if (acc.Body != null)
                        Error("Interface-Properties haben Accessoren ohne Rumpf (nur ';').", acc.Body.Span);
                }
                decl.Properties.Add(prop);
            }
            else
            {
                Error("Interfaces haben nur Methoden und Properties.", Span(memberStart));
                SkipBalanced();
            }
        }
        Expect(HelixTokenKind.RBrace);
        return decl;
    }

    /// <summary>
    /// Steht hier eine enum-Deklaration? Modifier ("public enum") müssen
    /// übersprungen werden, bevor das Schlüsselwort sichtbar ist.
    /// </summary>
    private bool IsEnumDeclaration()
    {
        int offset = SkipAttributeSections(0);
        while (IsModifier(Peek(offset).Kind)) offset++;
        return Peek(offset).Kind == HelixTokenKind.EnumKw;
    }

    /// <summary>Steht hier eine struct-Deklaration?</summary>
    private bool IsStructDeclaration()
    {
        int offset = SkipAttributeSections(0);
        while (IsModifier(Peek(offset).Kind)) offset++;
        return Peek(offset).Kind == HelixTokenKind.StructKw;
    }

    /// <summary>
    /// Parst eine struct-Deklaration. Structs sind immutable Klassen:
    /// nur get-Properties, kein null, Zuweisung kopiert (implizit sealed).
    /// </summary>
    private ClassDeclarationSyntax ParseStruct()
    {
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var structDoc = TakeDoc();
        var start = Current;
        var decl = new ClassDeclarationSyntax();
        decl.Span = Span(start);
        var modifiers = new List<HelixToken>();
        ParseModifiers(modifiers);

        Expect(HelixTokenKind.StructKw);
        decl.Name = ExpectIdentifier("Structname").Text;
        decl.IsStruct = true;

        // Typparameter: "struct Pair<K, V>".
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            while (true)
            {
                decl.TypeParameters.Add(ExpectIdentifier("Typparametername").Text);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        if (Current.Kind == HelixTokenKind.Colon)
        {
            Advance();
            decl.BaseName = ParseTypeSyntax().WrittenName;
            while (Current.Kind == HelixTokenKind.Comma)
            {
                Advance();
                decl.InterfaceNames.Add(ParseTypeSyntax().WrittenName);
            }
        }

        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            ParseClassMember(decl);
        }
        Expect(HelixTokenKind.RBrace);
        return decl;
    }

    private void ParseTopLevelMember(NamespaceDeclarationSyntax ns)
    {
        if (Current.Kind == HelixTokenKind.DocComment)
        {
            _pendingDoc.Add(Current.StringValue);
            Advance();
            return;
        }
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var topDoc = TakeDoc();

        if (IsEnumDeclaration())
        {
            var e = ParseEnum();
            e.Doc = topDoc;
            e.Attributes.AddRange(attributeList);
            ns.Enums.Add(e);
            return;
        }
        if (IsStructDeclaration())
        {
            var st = ParseStruct();
            st.Doc = topDoc;
            st.Attributes.AddRange(attributeList);
            ns.Classes.Add(st);
            return;
        }
        if (IsDelegateDeclaration())
        {
            var d = ParseDelegate();
            d.Doc = topDoc;
            d.Attributes.AddRange(attributeList);
            ns.Classes.Add(d);
            return;
        }
        if (IsInterfaceDeclaration())
        {
            var i = ParseInterface();
            i.Doc = topDoc;
            i.Attributes.AddRange(attributeList);
            ns.Interfaces.Add(i);
            return;
        }
        if (Current.Kind == HelixTokenKind.NamespaceKw)
        {
            var nested = ParseNamespace();
            if (nested.IsFileScoped)
            {
                // Auch innerhalb eines Blocks erlaubt: Inhalt verschmelzen.
                ns.Classes.AddRange(nested.Classes);
                foreach (var nestedInner in nested.Nested) ns.Nested.Add(nestedInner);
                return;
            }
            ns.Nested.Add(nested);
            return;
        }
        var classInfo = ParseClass();
        classInfo.Doc = topDoc;
        classInfo.Attributes.AddRange(attributeList);
        ns.Classes.Add(classInfo);
    }

    /// <summary>
    /// Sammelt Typparameter-Namen aus einem generischen Empfänger-Typ:
    /// "IEnumerable<T>" deklariert T, "List<List<K>>" deklariert K.
    /// Qualifizierte Namen (System.String) sind keine Typparameter.
    /// </summary>
    private static void SammeleTypparameter(string written, List<string> into)
    {
        int lt = written.IndexOf('<');
        if (lt < 0) return;
        string argsText = written[(lt + 1)..^1];
        int depth = 0;
        int start = 0;
        for (int i = 0; i <= argsText.Length; i++)
        {
            if (i < argsText.Length)
            {
                if (argsText[i] == '<') { depth++; continue; }
                if (argsText[i] == '>') { depth--; continue; }
                if (argsText[i] != ',' || depth > 0) { continue; }
            }
            string arg = argsText[start..i].Trim();
            start = i + 1;
            if (arg.Length == 0) continue;
            if (arg.Contains('<'))
            {
                SammeleTypparameter(arg, into);
                continue;
            }
            if (arg.Contains('.')) continue; // qualifizierter Typ, kein Typparameter
            if (arg.EndsWith("[]")) { arg = arg[..^2]; }
            if (!into.Contains(arg) && arg.Length > 0 && (char.IsLetter(arg[0]) || arg[0] == '_'))
            {
                bool allOk = arg.All(c => char.IsLetterOrDigit(c) || c == '_');
                if (allOk) { into.Add(arg); }
            }
        }
    }

    private ClassDeclarationSyntax ParseClass()
    {
        var start = Current;
        var classDecl = new ClassDeclarationSyntax();
        classDecl.Span = Span(start);
        ParseModifiers(classDecl.Modifiers);

        Expect(HelixTokenKind.ClassKw);
        classDecl.Name = ExpectIdentifier("Klassenname").Text;

        // Typparameter: "class List<T>" / "class Dict<K, V>".
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            while (true)
            {
                classDecl.TypeParameters.Add(ExpectIdentifier("Typparametername").Text);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        // Erweiterungsklasse: Empfänger als Parameter am Klassenkopf —
        // "extension class Text(string stg)". Die Methoden sehen ihn als
        // gewöhnlichen Parameter; beim Aufruf liefert ihn der Empfängerwert.
        if (classDecl.IsExtension && Current.Kind == HelixTokenKind.LParen)
        {
            Advance();
            var receiverType = ParseTypeSyntax();
            classDecl.ExtensionReceiverType = receiverType;
            classDecl.ExtensionReceiverName = ExpectIdentifier("Empfängername").Text;

            // Implizite Typparameter: "IEnumerable<T>" deklariert T als
            // Typparameter der Klasse (C#-14-Stil; explizite "class X<T>"
            // bleiben natürlich möglich).
            SammeleTypparameter(receiverType.WrittenName, classDecl.TypeParameters);
            Expect(HelixTokenKind.RParen);
        }

        if (Current.Kind == HelixTokenKind.Colon)
        {
            Advance();
            classDecl.BaseName = ParseTypeSyntax().WrittenName;
            // Weitere Basistypen: Interfaces (der Binder sortiert).
            while (Current.Kind == HelixTokenKind.Comma)
            {
                Advance();
                classDecl.InterfaceNames.Add(ParseTypeSyntax().WrittenName);
            }
        }

        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.DocComment)
            {
                _pendingDoc.Add(Current.StringValue);
                Advance();
                continue;
            }
            ParseClassMember(classDecl);
        }
        Expect(HelixTokenKind.RBrace);
        return classDecl;
    }

    private void ParseClassMember(ClassDeclarationSyntax classDecl)
    {
        var start = Current;
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var modifiers = new List<HelixToken>();
        ParseModifiers(modifiers);

        // Verschachtelte Klassen sind in v1 nicht vorgesehen.
        if (Current.Kind == HelixTokenKind.ClassKw)
        {
            Error("Verschachtelte Klassen werden in dieser Version nicht unterstützt.", Span(start));
            // Bis zur schließenden Klammer überspringen, damit es weitergeht.
            SkipBalanced();
            return;
        }

        // Konstruktor: "Klassenname(...)" – hier ist der geschriebene Name die
        // Klasse selbst; der Konstruktor hat keinen eigenen Membernamen.
        // (Muss VOR ParseTypeSyntax stehen, sonst verschluckt der Typ-Parser
        // den Klassennamen und '(' wird als Membername erwartet.)
        if (Current.Kind == HelixTokenKind.Identifier && Current.Text == classDecl.Name
            && Peek(1).Kind == HelixTokenKind.LParen)
        {
            var ctorName = Advance();
            var ctor = ParseConstructor(ctorName, start);
            ctor.Doc = TakeDoc();
            ctor.Attributes.AddRange(attributeList);
            ctor.Modifiers.AddRange(modifiers);
            classDecl.Members.Add(ctor);
            return;
        }

        var type = ParseTypeSyntax();

        // Indexer: "this[...]" – direkt am this-Token erkennen (vor allen
        // anderen Memberformen), sonst würde die Fehlerbehandlung hier
        // ohne Fortschritt laufen.
        if (Current.Kind == HelixTokenKind.ThisKw && Peek(1).Kind == HelixTokenKind.LBracket)
        {
            Advance(); // this
            Expect(HelixTokenKind.LBracket);
            var indexer = new PropertyDeclarationSyntax(type, "this", Span(start));
            indexer.Doc = TakeDoc();
            indexer.Attributes.AddRange(attributeList);
            indexer.Modifiers.AddRange(modifiers);
            ParseIndexerParameters(indexer.IndexParameters);
            Expect(HelixTokenKind.RBracket);
            ParseAccessors(indexer);
            classDecl.Members.Add(indexer);
            return;
        }

        var nameToken = ExpectIdentifier("Membername");

        // Konvertierungs-Operator: "implicit operator double(...)" — der
        // Typ-Parser hat "implicit"/"explicit" bereits als Typ-Namen gelesen
        // (das ist hier das Kennzeichen); der Membername ist "operator".
        if ((type.Name == "implicit" || type.Name == "explicit") && nameToken.Text == "operator")
        {
            bool istImplicit = type.Name == "implicit";
            var rueckgabeTyp = ParseTypeSyntax();
            string konvName = istImplicit ? "op_Implicit" : "op_Explicit";
            var conversionMethod = ParseMethodRest(rueckgabeTyp,
                new HelixToken(HelixTokenKind.Identifier, konvName, 0, "", Span(start)), start);
            conversionMethod.Doc = TakeDoc();
            conversionMethod.Attributes.AddRange(attributeList);
            conversionMethod.Modifiers.AddRange(modifiers);
            classDecl.Members.Add(conversionMethod);
            return;
        }

        // Operator-Überladung mit dem operator-Keyword nach dem Namen.
        if (nameToken.Text == "operator" && Current.Kind != HelixTokenKind.LParen)
        {
            // Shifts: "<<" / ">>" sind zwei Tokens (der Lexer kennt sie bewusst
            // nicht als Doppeltoken — siehe die generischen Schließklammern).
            string? opName = null;
            if (Current.Kind == HelixTokenKind.Lt && Peek(1).Kind == HelixTokenKind.Lt)
            {
                Advance(); Advance();
                opName = "op_LeftShift";
            }
            else if (Current.Kind == HelixTokenKind.Gt && Peek(1).Kind == HelixTokenKind.Gt)
            {
                Advance(); Advance();
                opName = "op_RightShift";
            }
            else if (IsOperatorToken(Current.Kind))
            {
                opName = OperatorMethodName(Current.Kind)
                    ?? throw new InvalidOperationException("unbekannter Operator");
                Advance();
            }
            if (opName != null)
            {
                var method = ParseMethodRest(type, new HelixToken(HelixTokenKind.Identifier, opName, 0, "", nameToken.Span), start);
                method.Doc = TakeDoc();
                method.Attributes.AddRange(attributeList);
                method.Modifiers.AddRange(modifiers);
                classDecl.Members.Add(method);
                return;
            }
        }

        if (Current.Kind == HelixTokenKind.LParen || Current.Kind == HelixTokenKind.Lt)
        {
            // Methode (auch generisch: "T Max<T>(...)") oder Konstruktor
            if (Current.Kind == HelixTokenKind.LParen && nameToken.Text == classDecl.Name)
            {
                var ctor = ParseConstructor(nameToken, start);
                ctor.Modifiers.AddRange(modifiers);
                classDecl.Members.Add(ctor);
            }
            else
            {
                var method = ParseMethodRest(type, nameToken, start);
                method.Doc = TakeDoc();
                method.Attributes.AddRange(attributeList);
                method.Modifiers.AddRange(modifiers);
                classDecl.Members.Add(method);
            }
        }
        else if (Current.Kind == HelixTokenKind.LBrace)
        {
            // Property
            var prop = ParsePropertyRest(type, nameToken, start);
            prop.Doc = TakeDoc();
            prop.Attributes.AddRange(attributeList);
            prop.Modifiers.AddRange(modifiers);
            classDecl.Members.Add(prop);
        }
        else
        {
            // Felddeklaration: Der bereits gelesene Name ist der erste
            // Deklarator (weitere folgen nach Kommas).
            var field = new FieldDeclarationSyntax(type, Span(start));
            field.Doc = TakeDoc();
            field.Attributes.AddRange(attributeList);
            field.Modifiers.AddRange(modifiers);
            ExpressionSyntax? firstInitializer = null;
            if (Current.Kind == HelixTokenKind.Assign)
            {
                Advance();
                firstInitializer = ParseExpression();
            }
            field.Declarators.Add(new VariableDeclaratorSyntax(nameToken.Text, firstInitializer, nameToken.Span));
            while (Current.Kind == HelixTokenKind.Comma)
            {
                Advance();
                field.Declarators.Add(ParseDeclarator());
            }
            Expect(HelixTokenKind.Semicolon);
            classDecl.Members.Add(field);
        }
    }

    /// <summary>Liest die Accessoren (get/set) einer Property oder eines Indexers.</summary>
    private void ParseAccessors(PropertyDeclarationSyntax prop)
    {
        Expect(HelixTokenKind.LBrace);
        while (Current.Kind is HelixTokenKind.GetKw or HelixTokenKind.SetKw)
        {
            var accStart = Current;
            var accessor = new AccessorDeclarationSyntax(Current.Kind, null, Span(accStart));
            Advance();

            // Accessor-Modifier (z. B. "private set") erlauben, aber prüft der Binder.
            while (IsModifier(Current.Kind)) { accessor.Modifiers.Add(Current); Advance(); }

            if (Current.Kind == HelixTokenKind.LBrace)
            {
                accessor.Body = ParseBlock();
            }
            else
            {
                Expect(HelixTokenKind.Semicolon);
            }
            prop.Accessors.Add(accessor);
        }
        Expect(HelixTokenKind.RBrace);
    }

    /// <summary>Parameterliste eines Indexers: "int index" ohne Klammern, durch Kommas getrennt.</summary>
    private void ParseIndexerParameters(List<ParameterSyntax> parameters)
    {
        if (Current.Kind == HelixTokenKind.RBracket) return;
        while (true)
        {
            var start = Current;
            var type = ParseTypeSyntax();
            string name = ExpectIdentifier("Index-Parametername").Text;
            parameters.Add(new ParameterSyntax(type, name, Span(start)));
            if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
            break;
        }
    }

    private VariableDeclaratorSyntax ParseDeclarator()
    {
        var start = Current;
        string name = ExpectIdentifier("Variablenname").Text;
        ExpressionSyntax? init = null;
        if (Current.Kind == HelixTokenKind.Assign)
        {
            Advance();
            init = ParseExpression();
        }
        return new VariableDeclaratorSyntax(name, init, Span(start));
    }

    private ConstructorDeclarationSyntax ParseConstructor(HelixToken nameToken, HelixToken start)
    {
        var ctor = new ConstructorDeclarationSyntax(nameToken.Text, new BlockSyntax(), Span(start));
        ParseParameters(ctor.Parameters);

        if (Current.Kind == HelixTokenKind.Colon)
        {
            Advance();
            var baseToken = Expect(HelixTokenKind.BaseKw, "'base'");
            Expect(HelixTokenKind.LParen);
            ctor.BaseArguments = ParseArguments();
        }

        ctor.Body = ParseBlock();
        return ctor;
    }

    private MethodDeclarationSyntax ParseMethodRest(TypeSyntax returnType, HelixToken nameToken, HelixToken start)
    {
        var method = new MethodDeclarationSyntax(returnType, nameToken.Text, null, Span(start));

        // Generische Methode: "T Max<T>(T a, T b)" – Typparameter nach dem Namen.
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            while (true)
            {
                method.TypeParameters.Add(ExpectIdentifier("Typparametername").Text);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        ParseParameters(method.Parameters);

        if (Current.Kind == HelixTokenKind.Semicolon)
        {
            // abstract oder extern: kein Rumpf
            Advance();
        }
        else
        {
            method.Body = ParseBlock();
        }
        return method;
    }

    private PropertyDeclarationSyntax ParsePropertyRest(TypeSyntax type, HelixToken nameToken, HelixToken start)
    {
        var prop = new PropertyDeclarationSyntax(type, nameToken.Text, Span(start));
        ParseAccessors(prop);
        return prop;
    }

    private void ParseParameters(List<ParameterSyntax> parameters)
    {
        Expect(HelixTokenKind.LParen);
        if (Current.Kind != HelixTokenKind.RParen)
        {
            while (true)
            {
                var start = Current;
                bool isParams = Current.Kind == HelixTokenKind.ParamsKw;
                if (isParams) Advance();
                bool isOut = Current.Kind == HelixTokenKind.OutKw;
                bool isRef = !isOut && Current.Kind == HelixTokenKind.RefKw;
                if (isOut || isRef) Advance();
                var type = ParseTypeSyntax();
                string name = ExpectIdentifier("Parametername").Text;
                var param = new ParameterSyntax(type, name, Span(start))
                {
                    IsParams = isParams,
                    IsOut = isOut,
                    IsRef = isRef,
                };

                // Optionaler Parameter: "= Literal" (Konstanten in v1).
                if (Current.Kind == HelixTokenKind.Assign)
                {
                    Advance();
                    param.DefaultValue = ParseExpression();
                }
                parameters.Add(param);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
        }
        Expect(HelixTokenKind.RParen);
    }

    private List<ExpressionSyntax> ParseArguments()
    {
        var args = new List<ExpressionSyntax>();
        if (Current.Kind != HelixTokenKind.RParen)
        {
            while (true)
            {
                if (Current.Kind == HelixTokenKind.OutKw || Current.Kind == HelixTokenKind.RefKw)
                {
                    // out/ref-Argument: "out x" oder "out int x" (Inline-Deklaration).
                    bool isRef = Current.Kind == HelixTokenKind.RefKw;
                    Advance();
                    var argStart = Current;
                    if (Current.Kind == HelixTokenKind.VarKw
                        || Current.IsPrimitiveTypeKeyword
                        || (Current.Kind == HelixTokenKind.Identifier
                            && Peek(1).Kind == HelixTokenKind.Identifier))
                    {
                        // Inline-Deklaration: "out int x" / "out var x".
                        var type = ParseTypeSyntax();
                        string name = ExpectIdentifier("Argumentname").Text;
                        args.Add(new OutArgumentSyntax(isRef, type, name, Span(argStart)));
                    }
                    else
                    {
                        // Bestehende Variable: "out x".
                        var expression = ParseExpression();
                        args.Add(new OutArgumentSyntax(isRef, null, null, expression.Span) { Value = expression });
                    }
                }
                else
                {
                    args.Add(ParseExpression());
                }
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
        }
        Expect(HelixTokenKind.RParen);
        return args;
    }

    // ------------------------------------------------------------------
    // Anweisungen
    // ------------------------------------------------------------------

    private BlockSyntax ParseBlock()
    {
        var start = Current;
        var block = new BlockSyntax { Span = Span(start) };
        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            // ///-Kommentare in Rümpfen werden nicht an Deklarationen gehängt.
            if (Current.Kind == HelixTokenKind.DocComment) { Advance(); continue; }
            var stmt = ParseStatement();
            if (stmt != null) block.Statements.Add(stmt);
        }
        Expect(HelixTokenKind.RBrace);
        return block;
    }

    /// <summary>
    /// Parst eine using-Anweisung und baut sie als äquivalente Syntax auf:
    ///   using (Typ name = init) { rumpf }
    ///   ->  { Typ name = init; try { rumpf } finally { name.Close(); } }
    /// Der Compiler kennt kein IDisposable-Interface — geschlossen wird
    /// über eine parameterlose Close()-Methode (Stream und FileStream
    /// haben sie; eigene Klassen können sie bereitstellen).
    /// </summary>
    private StatementSyntax ParseUsingStatement()
    {
        var start = Current;
        Advance(); // using
        Expect(HelixTokenKind.LParen);
        var type = ParseTypeSyntax();
        string name = ExpectIdentifier("Ressourcenname").Text;
        Expect(HelixTokenKind.Assign);
        var init = ParseExpression();
        Expect(HelixTokenKind.RParen);
        var body = ParseBlock();

        // Deklaration: "Typ name = init;"
        var deklaration = new LocalDeclarationStatementSyntax(type, start.Span);
        deklaration.Declarators.Add(new VariableDeclaratorSyntax(name, init, start.Span));

        // finally { name.Close(); }
        var closeCall = new InvocationExpressionSyntax(
            new MemberAccessExpressionSyntax(
                new IdentifierExpressionSyntax(name, start.Span), "Close", start.Span),
            start.Span);
        var finallyBlock = new BlockSyntax { Span = start.Span };
        finallyBlock.Statements.Add(new ExpressionStatementSyntax(closeCall, start.Span));

        // try { rumpf } finally { ... }
        var tryStmt = new TryStatementSyntax(body, start.Span);
        tryStmt.Finally = finallyBlock;

        // Äußerer Block: Deklaration + try/finally (name bleibt im Geltungsbereich).
        var äußererBlock = new BlockSyntax { Span = start.Span };
        äußererBlock.Statements.Add(deklaration);
        äußererBlock.Statements.Add(tryStmt);
        return äußererBlock;
    }

    private StatementSyntax? ParseStatement()
    {
        var start = Current;
        switch (Current.Kind)
        {
            case HelixTokenKind.LBrace:
                return ParseBlock();

            case HelixTokenKind.Semicolon:
                Advance(); // leere Anweisung – ignoriert
                return null;

            case HelixTokenKind.YieldKw:
                Advance();
                if (Current.Kind == HelixTokenKind.ReturnKw)
                {
                    Advance();
                    var yieldValue = ParseExpression();
                    Expect(HelixTokenKind.Semicolon);
                    return new YieldReturnStatementSyntax { Expression = yieldValue, Span = start.Span };
                }
                if (Current.Kind == HelixTokenKind.BreakKw)
                {
                    Advance();
                    Expect(HelixTokenKind.Semicolon);
                    return new YieldBreakStatementSyntax { Span = start.Span };
                }
                Error("'yield' erwartet 'return' oder 'break'.", start.Span);
                return null;

            case HelixTokenKind.UsingKw when Peek(1).Kind == HelixTokenKind.LParen:
                // using-Anweisung: "using (Typ name = ausdruck) { ... }" —
                // Desugaring zu Deklaration + try/finally mit Close().
                return ParseUsingStatement();

            case HelixTokenKind.IfKw:
                Advance();
                Expect(HelixTokenKind.LParen);
                var cond = ParseExpression();
                Expect(HelixTokenKind.RParen);
                var then = ParseStatement() ?? new BlockSyntax();
                StatementSyntax? elseStmt = null;
                if (Current.Kind == HelixTokenKind.ElseKw)
                {
                    Advance();
                    elseStmt = ParseStatement();
                }
                return new IfStatementSyntax(cond, then, elseStmt, Span(start));

            case HelixTokenKind.WhileKw:
                Advance();
                Expect(HelixTokenKind.LParen);
                var whileCond = ParseExpression();
                Expect(HelixTokenKind.RParen);
                var whileBody = ParseStatement() ?? new BlockSyntax();
                return new WhileStatementSyntax(whileCond, whileBody, Span(start));

            case HelixTokenKind.DoKw:
                {
                    Advance(); // do
                    var doBody = ParseStatement() ?? new BlockSyntax();
                    Expect(HelixTokenKind.WhileKw);
                    Expect(HelixTokenKind.LParen);
                    var doCond = ParseExpression();
                    Expect(HelixTokenKind.RParen);
                    Expect(HelixTokenKind.Semicolon);
                    return new DoWhileStatementSyntax(doBody, doCond, Span(start));
                }

            case HelixTokenKind.SwitchKw:
                return ParseSwitch(start);

            case HelixTokenKind.ForeachKw:
                {
                    Advance(); // foreach
                    Expect(HelixTokenKind.LParen);
                    var varType = ParseTypeSyntax();
                    string varName = ExpectIdentifier("Schleifenvariablenname").Text;
                    Expect(HelixTokenKind.InKw);
                    var collection = ParseExpression();
                    Expect(HelixTokenKind.RParen);
                    var body = ParseStatement() ?? new BlockSyntax();
                    return new ForEachStatementSyntax(varType, varName, collection, body, Span(start));
                }

            case HelixTokenKind.ForKw:
                return ParseFor(start);

            case HelixTokenKind.ReturnKw:
                Advance();
                ExpressionSyntax? returnValue = null;
                if (Current.Kind != HelixTokenKind.Semicolon) returnValue = ParseExpression();
                Expect(HelixTokenKind.Semicolon);
                return new ReturnStatementSyntax(returnValue, Span(start));

            case HelixTokenKind.BreakKw:
                Advance();
                Expect(HelixTokenKind.Semicolon);
                return new BreakStatementSyntax { Span = Span(start) };

            case HelixTokenKind.ContinueKw:
                Advance();
                Expect(HelixTokenKind.Semicolon);
                return new ContinueStatementSyntax { Span = Span(start) };

            case HelixTokenKind.ThrowKw:
                Advance();
                var thrown = ParseExpression();
                Expect(HelixTokenKind.Semicolon);
                return new ThrowStatementSyntax(thrown, Span(start));

            case HelixTokenKind.TryKw:
                return ParseTry(start);

            default:
                // Lokale Deklaration oder Ausdrucksanweisung
                if (IsLocalDeclarationStart())
                {
                    var type = ParseTypeSyntax();
                    var local = new LocalDeclarationStatementSyntax(type, Span(start));
                    local.Declarators.Add(ParseDeclarator());
                    while (Current.Kind == HelixTokenKind.Comma)
                    {
                        Advance();
                        local.Declarators.Add(ParseDeclarator());
                    }
                    Expect(HelixTokenKind.Semicolon);
                    return local;
                }

                var expr = ParseExpression();
                Expect(HelixTokenKind.Semicolon);
                return new ExpressionStatementSyntax(expr, Span(start));
        }
    }

    private StatementSyntax ParseFor(HelixToken start)
    {
        Advance(); // for
        Expect(HelixTokenKind.LParen);

        StatementSyntax? initializer = null;
        if (Current.Kind != HelixTokenKind.Semicolon)
        {
            if (IsLocalDeclarationStart())
            {
                var type = ParseTypeSyntax();
                var local = new LocalDeclarationStatementSyntax(type, Span(Current));
                local.Declarators.Add(ParseDeclarator());
                while (Current.Kind == HelixTokenKind.Comma)
                {
                    Advance();
                    local.Declarators.Add(ParseDeclarator());
                }
                initializer = local;
            }
            else
            {
                var expr = ParseExpression();
                initializer = new ExpressionStatementSyntax(expr, Span(Current));
            }
        }
        Expect(HelixTokenKind.Semicolon);

        ExpressionSyntax? condition = null;
        if (Current.Kind != HelixTokenKind.Semicolon) condition = ParseExpression();
        Expect(HelixTokenKind.Semicolon);

        ExpressionSyntax? update = null;
        if (Current.Kind != HelixTokenKind.RParen) update = ParseExpression();
        Expect(HelixTokenKind.RParen);

        var body = ParseStatement() ?? new BlockSyntax();
        return new ForStatementSyntax(initializer, condition, update, body, Span(start));
    }

    private EnumDeclarationSyntax ParseEnum()
    {
        var attributeList = new List<AttributeSyntax>();
        ParseAttributeSections(attributeList);
        var enumDoc = TakeDoc();
        var start = Current;
        var decl = new EnumDeclarationSyntax(Span(start));
        var modifier = new List<HelixToken>();
        ParseModifiers(modifier);
        decl.IsPublic = modifier.Any(m => m.Kind == HelixTokenKind.PublicKw);
        Expect(HelixTokenKind.EnumKw);
        decl.Name = ExpectIdentifier("Enumname").Text;
        Expect(HelixTokenKind.LBrace);

        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            // ///-Zeilen vor Enum-Werten verwerfen (v1: keine Wert-Doku).
            if (Current.Kind == HelixTokenKind.DocComment) { Advance(); continue; }
            var memberStart = Current;
            string name = ExpectIdentifier("Enum-Membername").Text;
            ExpressionSyntax? value = null;
            if (Current.Kind == HelixTokenKind.Assign)
            {
                Advance();
                value = ParseExpression();
            }
            decl.Members.Add(new EnumMemberSyntax(name, value, Span(memberStart)));
            if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
            break;
        }
        Expect(HelixTokenKind.RBrace);
        return decl;
    }

    /// <summary>
    /// "switch (ausdruck) { case 1: ... default: ... }" – case-Labels sind
    /// Konstantenausdrücke (Literal, const-Feld, enum-Konstante). Mehrere
    /// Labels dürfen eine Sektion teilen. Kein Fallthrough: Nach jeder
    /// Sektion wird automatisch zum Ende gesprungen.
    /// </summary>
    private StatementSyntax ParseSwitch(HelixToken start)
    {
        Advance(); // switch
        Expect(HelixTokenKind.LParen);
        var condition = ParseExpression();
        Expect(HelixTokenKind.RParen);
        Expect(HelixTokenKind.LBrace);

        var switchStmt = new SwitchStatementSyntax(condition, Span(start));
        while (Current.Kind is HelixTokenKind.CaseKw or HelixTokenKind.DefaultKw)
        {
            var section = new SwitchSectionSyntax { Span = Span(Current) };
            while (Current.Kind is HelixTokenKind.CaseKw or HelixTokenKind.DefaultKw)
            {
                var labelStart = Current;
                if (Current.Kind == HelixTokenKind.CaseKw)
                {
                    Advance();
                    var value = ParseExpression();
                    section.Labels.Add(new SwitchLabelSyntax(value, Span(labelStart)));
                }
                else
                {
                    Advance(); // default
                    section.Labels.Add(new SwitchLabelSyntax(null, Span(labelStart)));
                }
                Expect(HelixTokenKind.Colon);
            }

            // Anweisungen bis zum nächsten case/default oder zur schließenden Klammer.
            while (Current.Kind != HelixTokenKind.CaseKw && Current.Kind != HelixTokenKind.DefaultKw
                   && Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
            {
                var stmt = ParseStatement();
                if (stmt != null) section.Statements.Add(stmt);
            }
            switchStmt.Sections.Add(section);
        }
        Expect(HelixTokenKind.RBrace);
        return switchStmt;
    }

    private StatementSyntax ParseTry(HelixToken start)
    {        Advance(); // try
        var tryStmt = new TryStatementSyntax(ParseBlock(), Span(start));

        while (Current.Kind == HelixTokenKind.CatchKw)
        {
            var catchStart = Current;
            Advance();
            TypeSyntax? catchType = null;
            string? variableName = null;

            if (Current.Kind == HelixTokenKind.LParen)
            {
                Advance();
                catchType = ParseTypeSyntax();
                if (Current.Kind == HelixTokenKind.Identifier) variableName = ExpectIdentifier("Ausnahmevariablenname").Text;
                Expect(HelixTokenKind.RParen);
            }

            var body = ParseBlock();
            tryStmt.Catches.Add(new CatchClauseSyntax(catchType, variableName, body, Span(catchStart)));
        }

        // Optionaler finally-Block.
        if (Current.Kind == HelixTokenKind.FinallyKw)
        {
            Advance();
            tryStmt.Finally = ParseBlock();
        }

        if (tryStmt.Catches.Count == 0 && tryStmt.Finally == null)
        {
            Error("try erwartet mindestens eine catch-Klausel oder einen finally-Block.", Span(start));
        }
        return tryStmt;
    }

    // ------------------------------------------------------------------
    // Ausdrücke
    // ------------------------------------------------------------------

    private ExpressionSyntax ParseExpression() => ParseAssignment();

    private ExpressionSyntax ParseAssignment()
    {
        var left = ParseTernary();

        var op = Current.Kind switch
        {
            HelixTokenKind.Assign => AssignmentOperatorKind.Assign,
            HelixTokenKind.PlusAssign => AssignmentOperatorKind.PlusAssign,
            HelixTokenKind.MinusAssign => AssignmentOperatorKind.MinusAssign,
            HelixTokenKind.StarAssign => AssignmentOperatorKind.StarAssign,
            HelixTokenKind.SlashAssign => AssignmentOperatorKind.SlashAssign,
            HelixTokenKind.PercentAssign => AssignmentOperatorKind.PercentAssign,
            _ => (AssignmentOperatorKind?)null,
        };

        if (op != null)
        {
            Advance();
            var value = ParseAssignment(); // rechtsassoziativ
            return new AssignmentExpressionSyntax(op.Value, left, value, left.Span);
        }
        return left;
    }

    private ExpressionSyntax ParseTernary()
    {
        var cond = ParseBinary(0);
        if (Current.Kind == HelixTokenKind.Question)
        {
            Advance();
            var whenTrue = ParseExpression();
            Expect(HelixTokenKind.Colon);
            var whenFalse = ParseAssignment();
            return new TernaryExpressionSyntax(cond, whenTrue, whenFalse, cond.Span);
        }
        return cond;
    }

    /// <summary>
    /// Rangfolge-Stufen für binäre Operatoren (kleinere Zahl bindet schwächer).
    /// </summary>
    private static int BinaryPrecedence(HelixTokenKind kind) => kind switch
    {
        HelixTokenKind.OrOr => 1,
        HelixTokenKind.AndAnd => 2,
        HelixTokenKind.Pipe => 3,           // bitweises Oder
        HelixTokenKind.Caret => 4,          // bitweises Xor
        HelixTokenKind.Amp => 5,            // bitweises Und
        HelixTokenKind.Eq or HelixTokenKind.Ne => 6,
        HelixTokenKind.Lt or HelixTokenKind.Gt or HelixTokenKind.Le or HelixTokenKind.Ge => 7,
        // "<<"/">>" sind zwei Tokens und werden in ParseBinary gesondert
        // erkannt (Stufe 8) – so bleiben generische Schließklammern ">>"
        // (z. B. List<List<int>>) intakt.
        HelixTokenKind.Plus or HelixTokenKind.Minus => 9,
        HelixTokenKind.Star or HelixTokenKind.Slash or HelixTokenKind.Percent => 10,
        _ => 0,
    };

    private static BinaryOperatorKind? ToBinaryOperator(HelixTokenKind kind) => kind switch
    {
        HelixTokenKind.OrOr => BinaryOperatorKind.OrOr,
        HelixTokenKind.AndAnd => BinaryOperatorKind.AndAnd,
        HelixTokenKind.Eq => BinaryOperatorKind.Eq,
        HelixTokenKind.Ne => BinaryOperatorKind.Ne,
        HelixTokenKind.Lt => BinaryOperatorKind.Lt,
        HelixTokenKind.Gt => BinaryOperatorKind.Gt,
        HelixTokenKind.Le => BinaryOperatorKind.Le,
        HelixTokenKind.Ge => BinaryOperatorKind.Ge,
        HelixTokenKind.Plus => BinaryOperatorKind.Add,
        HelixTokenKind.Minus => BinaryOperatorKind.Sub,
        HelixTokenKind.Star => BinaryOperatorKind.Mul,
        HelixTokenKind.Slash => BinaryOperatorKind.Div,
        HelixTokenKind.Percent => BinaryOperatorKind.Mod,
        HelixTokenKind.Amp => BinaryOperatorKind.BitAnd,
        HelixTokenKind.Pipe => BinaryOperatorKind.BitOr,
        HelixTokenKind.Caret => BinaryOperatorKind.BitXor,
        _ => null,
    };

    private ExpressionSyntax ParseBinary(int minPrecedence)
    {
        var left = ParseUnary();
        while (true)
        {
            // Der is-Operator bindet wie die relationalen Operatoren.
            if (Current.Kind == HelixTokenKind.IsKw && minPrecedence <= 7)
            {
                Advance();
                var isType = ParseTypeSyntax(); // auch Primitive wie "is string"
                string musterName = "";
                if (Current.Kind == HelixTokenKind.Identifier)
                {
                    // is-Muster: "x is Hund h" — die Variable im Then-Zweig.
                    musterName = Advance().Text;
                }
                // WrittenName (inkl. Typargumente + Array-Suffix) — sonst
                // verliert ein generischer is-Typ wie "is List<T>" die Argumente.
                left = new IsExpressionSyntax(left, isType.WrittenName, musterName, left.Span);
                continue;
            }

            // Null-coalescing: "??" bindet am schwächsten (wie in C#).
            if (minPrecedence <= 1 && Current.Kind == HelixTokenKind.QuestionQuestion)
            {
                Advance();
                var rightSide = ParseBinary(minPrecedence);
                left = new BinaryExpressionSyntax(BinaryOperatorKind.NullCoalescing, left, rightSide, left.Span);
                continue;
            }

            // Verschiebungen: "<<" bzw. ">>" sind zwei Tokens (der Lexer
            // kennt sie bewusst nicht als Doppeltoken, damit generische
            // Schließklammern wie "List<List<int>>" funktionieren).
            if (minPrecedence <= 8
                && ((Current.Kind == HelixTokenKind.Lt && Peek(1).Kind == HelixTokenKind.Lt)
                    || (Current.Kind == HelixTokenKind.Gt && Peek(1).Kind == HelixTokenKind.Gt)))
            {
                bool isLeftShift = Current.Kind == HelixTokenKind.Lt;
                Advance();
                Advance();
                var shiftRight = ParseBinary(9); // linksassoziativ
                left = new BinaryExpressionSyntax(isLeftShift ? BinaryOperatorKind.Shl : BinaryOperatorKind.Shr,
                    left, shiftRight, left.Span);
                continue;
            }

            int precedence = BinaryPrecedence(Current.Kind);
            if (precedence == 0 || precedence < minPrecedence) break;

            var opToken = Current;
            BinaryOperatorKind op = ToBinaryOperator(opToken.Kind)!.Value;
            Advance();
            var right = ParseBinary(precedence + 1); // linksassoziativ
            left = new BinaryExpressionSyntax(op, left, right, left.Span);
        }
        return left;
    }

    private ExpressionSyntax ParseUnary()
    {
        var start = Current;
        if (Current.Kind == HelixTokenKind.Not)
        {
            Advance();
            return new UnaryExpressionSyntax(UnaryOperatorKind.Not, ParseUnary(), Span(start));
        }
        if (Current.Kind == HelixTokenKind.Minus)
        {
            Advance();
            return new UnaryExpressionSyntax(UnaryOperatorKind.Minus, ParseUnary(), Span(start));
        }
        if (Current.Kind == HelixTokenKind.Tilde)
        {
            Advance();
            return new UnaryExpressionSyntax(UnaryOperatorKind.Tilde, ParseUnary(), Span(start));
        }
        return ParsePostfix();
    }

    private ExpressionSyntax ParsePostfix()
    {
        var expr = ParsePrimary();
        var invocationTypArgs = new List<TypeSyntax>();
        while (true)
        {
            switch (Current.Kind)
            {
                case HelixTokenKind.Dot:
                    {
                        Advance();
                        var member = ExpectIdentifier("Membername");
                        expr = new MemberAccessExpressionSyntax(expr, member.Text, expr.Span);
                        break;
                    }
                case HelixTokenKind.QuestionDot:
                    {
                        // Null-conditional: "x?.Member" — liefert null bei null-Empfänger.
                        Advance();
                        var member = ExpectIdentifier("Membername");
                        var access = new MemberAccessExpressionSyntax(expr, member.Text, expr.Span);
                        access.IsNullConditional = true;
                        expr = access;
                        break;
                    }
                case HelixTokenKind.Lt when IsTypeArgumentList():
                    {
                        // Explizite Typargumente: "Max<int>(1, 2)".
                        Advance();
                        while (true)
                        {
                            invocationTypArgs.Add(ParseTypeSyntax());
                            if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                            break;
                        }
                        Expect(HelixTokenKind.Gt);
                        break;
                    }
                case HelixTokenKind.LParen:
                    {
                        Advance();
                        var invocation = new InvocationExpressionSyntax(expr, expr.Span);
                        foreach (var arg in ParseArguments()) invocation.Arguments.Add(arg);
                        invocation.TypeArguments.AddRange(invocationTypArgs);
                        invocationTypArgs = new List<TypeSyntax>();
                        expr = invocation;
                        break;
                    }
                case HelixTokenKind.LBracket:
                    {
                        Advance();
                        var index = ParseExpression();
                        Expect(HelixTokenKind.RBracket);
                        expr = new ElementAccessExpressionSyntax(expr, index, expr.Span);
                        break;
                    }
                case HelixTokenKind.PlusPlus:
                    {
                        Advance();
                        expr = new PostfixExpressionSyntax(PostfixOperatorKind.Increment, expr, expr.Span);
                        break;
                    }
                case HelixTokenKind.MinusMinus:
                    {
                        Advance();
                        expr = new PostfixExpressionSyntax(PostfixOperatorKind.Decrement, expr, expr.Span);
                        break;
                    }
                default:
                    return expr;
            }
        }
    }

    private ExpressionSyntax ParsePrimary()
    {
        var start = Current;
        switch (Current.Kind)
        {
            case HelixTokenKind.Identifier when Peek(1).Kind == HelixTokenKind.Arrow:
                // "x => ..." — einzelner typinferierter Parameter.
                {
                    var lambda = new LambdaExpressionSyntax(Span(start));
                    lambda.Parameters.Add(new LambdaParameterSyntax(Advance().Text, start.Span));
                    Advance(); // =>
                    ParseLambdaBody(lambda);
                    return lambda;
                }
            case HelixTokenKind.LParen when IstLambdaStart():
                return ParseLambda();

            case HelixTokenKind.IntLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Int, CurrentAt(start).IntValue, 0, '\0', "", Span(start));

            case HelixTokenKind.DoubleLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Double, 0, CurrentAt(start).DoubleValue, '\0', "", Span(start));

            case HelixTokenKind.LongLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Long, 0, CurrentAt(start).DoubleValue, '\0', "", Span(start));

            case HelixTokenKind.CharLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Char, 0, 0, (char)CurrentAt(start).IntValue, "", Span(start));

            case HelixTokenKind.StringLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.String, 0, 0, '\0', CurrentAt(start).StringValue, Span(start));

            case HelixTokenKind.InterpolatedString:
                return ParseInterpolatedString();

            case HelixTokenKind.TrueKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.True, 0, 0, '\0', "", Span(start));

            case HelixTokenKind.FalseKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.False, 0, 0, '\0', "", Span(start));

            case HelixTokenKind.NullKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", Span(start));

            case HelixTokenKind.ThisKw:
                Advance();
                return new ThisExpressionSyntax { Span = Span(start) };

            case HelixTokenKind.BaseKw:
                Advance();
                return new BaseExpressionSyntax { Span = Span(start) };

            case HelixTokenKind.NewKw:
                return ParseNew();

            case HelixTokenKind.LParen:
                {
                    // Unterscheidung Cast "(Typ) x" gegen Klammern "(a + b)".
                    if (IsCastStart())
                    {
                        Advance(); // (
                        var type = ParseTypeSyntax();
                        Expect(HelixTokenKind.RParen);
                        var operand = ParseUnary();
                        return new CastExpressionSyntax(type.Name + (type.IsArray ? "[]" : ""), operand, Span(start));
                    }
                    Advance();
                    var inner = ParseExpression();
                    Expect(HelixTokenKind.RParen);
                    return new ParenthesizedExpressionSyntax(inner, Span(start));
                }

            case HelixTokenKind.Identifier:
                Advance();
                return new IdentifierExpressionSyntax(CurrentAt(start).Text, Span(start));

            // Primitiv-Schlüsselwörter in Ausdrucksposition (z. B. "int.Parse",
            // "String.IsNullOrEmpty"): wie ein Bezeichner behandeln; der Binder
            // löst sie über die Brückenklassen der BCL auf.
            case HelixTokenKind.IntKw:
            case HelixTokenKind.LongKw:
            case HelixTokenKind.FloatKw:
            case HelixTokenKind.ByteKw:
            case HelixTokenKind.DoubleKw:
            case HelixTokenKind.CharKw:
            case HelixTokenKind.BoolKw:
            case HelixTokenKind.StringKw:
            case HelixTokenKind.ObjectKw:
                Advance();
                return new IdentifierExpressionSyntax(CurrentAt(start).Text, Span(start));

            default:
                Error($"Ausdruck erwartet, aber '{Current.Text}' gefunden.", Current.Span);
                Advance(); // über das fehlerhafte Token hinweglesen
                return new LiteralExpressionSyntax(LiteralKind.Int, 0, 0, '\0', "", Span(start));
        }
    }

    private ExpressionSyntax ParseNew()
    {
        var start = Current;
        Advance(); // new

        // Elementtyp: Bezeichnerkette oder primitives Schlüsselwort
        string typeName;
        if (Current.IsPrimitiveTypeKeyword && Current.Kind != HelixTokenKind.VoidKw)
        {
            typeName = Current.Text;
            Advance();
        }
        else
        {
            typeName = ParseDottedName("Typname nach 'new'");
        }

        // Typargumente für generische Typen: "new List<int>()".
        if (Current.Kind == HelixTokenKind.Lt)
        {
            Advance();
            var args = new List<string>();
            while (true)
            {
                args.Add(ParseTypeSyntax().WrittenName);
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
            typeName += "<" + string.Join(", ", args) + ">";
        }

        if (Current.Kind == HelixTokenKind.LParen)
        {
            Advance();
            var newObj = new NewObjectExpressionSyntax(typeName, Span(start));
            foreach (var arg in ParseArguments()) newObj.Arguments.Add(arg);
            return newObj;
        }

        if (Current.Kind == HelixTokenKind.LBracket)
        {
            Advance();
            if (Current.Kind == HelixTokenKind.RBracket)
            {
                // new int[] { ... }
                Advance();
                Expect(HelixTokenKind.LBrace);
                var elements = new List<ExpressionSyntax>();
                if (Current.Kind != HelixTokenKind.RBrace)
                {
                    while (true)
                    {
                        elements.Add(ParseExpression());
                        if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                        break;
                    }
                }
                Expect(HelixTokenKind.RBrace);
                return new ArrayCreationExpressionSyntax(typeName, null, elements, Span(start));
            }

            var size = ParseExpression();
            Expect(HelixTokenKind.RBracket);
            return new ArrayCreationExpressionSyntax(typeName, size, null, Span(start));
        }

        Error("'(' oder '[' nach 'new' erwartet.", Span(start));
        return new LiteralExpressionSyntax(LiteralKind.Null, 0, 0, '\0', "", Span(start));
    }

    // ------------------------------------------------------------------
    // Hilfsfunktionen
    // ------------------------------------------------------------------

    private TypeSyntax ParseTypeSyntax()
    {
        var start = Current;
        string name;
        if (Current.IsPrimitiveTypeKeyword)
        {
            name = Current.Text;
            Advance();
        }
        else if (Current.Kind == HelixTokenKind.VarKw)
        {
            // var: Typ-Inferenz beim Binder (nur lokale Variablen).
            name = "var";
            Advance();
        }
        else
        {
            name = ParseDottedName("Typname");
        }

        var type = new TypeSyntax(name, false, Span(start));

        // Typargumente: "List<int>", "Dict<string, Person>".
        if (Current.Kind == HelixTokenKind.Lt && !type.IsPrimitive)
        {
            Advance();
            while (true)
            {
                type.GenericArguments.Add(ParseTypeSyntax());
                if (Current.Kind == HelixTokenKind.Comma) { Advance(); continue; }
                break;
            }
            Expect(HelixTokenKind.Gt);
        }

        bool isArray = false;
        if (Current.Kind == HelixTokenKind.LBracket && Peek(1).Kind == HelixTokenKind.RBracket)
        {
            Advance(); Advance();
            isArray = true;
        }
        type.IsArray = isArray;

        // Nullable-Annotation: "?-Suffix (nur Referenz-Typen — der Binder
        // lehnt Wertetypen ab). Nicht Teil des WrittenNames.
        if (Current.Kind == HelixTokenKind.Question)
        {
            Advance();
            type.IsNullable = true;
        }
        return type;
    }

    private string ParseDottedName(string what)
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(ExpectIdentifier(what).Text);
        while (Current.Kind == HelixTokenKind.Dot)
        {
            Advance();
            sb.Append('.');
            sb.Append(ExpectIdentifier(what).Text);
        }
        return sb.ToString();
    }

    private void ParseModifiers(List<HelixToken> into)
    {
        while (IsModifier(Current.Kind))
        {
            into.Add(Current);
            Advance();
        }
    }

    private static bool IsModifier(HelixTokenKind kind) => kind is
        HelixTokenKind.PublicKw or HelixTokenKind.PrivateKw or HelixTokenKind.InternalKw or HelixTokenKind.ProtectedKw
        or HelixTokenKind.StaticKw or HelixTokenKind.VirtualKw or HelixTokenKind.OverrideKw or HelixTokenKind.AbstractKw
        or HelixTokenKind.SealedKw or HelixTokenKind.ReadOnlyKw or HelixTokenKind.ConstKw or HelixTokenKind.ExternKw
        or HelixTokenKind.TestKw or HelixTokenKind.ExtensionKw;

    /// <summary>Steht hier der Anfang einer lokalen Variablendeklaration?</summary>
    private bool IsLocalDeclarationStart()
    {
        if (Current.Kind is HelixTokenKind.IntKw or HelixTokenKind.LongKw or HelixTokenKind.FloatKw
            or HelixTokenKind.ByteKw or HelixTokenKind.DoubleKw or HelixTokenKind.CharKw
            or HelixTokenKind.BoolKw or HelixTokenKind.StringKw or HelixTokenKind.ObjectKw)
            return true;

        // var x = ...: Typ-Inferenz (das erste Token ist das var-Schlüsselwort).
        if (Current.Kind == HelixTokenKind.VarKw && Peek(1).Kind == HelixTokenKind.Identifier)
            return true;

        // Punktierte Typnamen: "System.Collections.ArrayList liste" – die
        // Kette aus Bezeichnern wird durchlaufen; folgt am Ende ein
        // Bezeichner (der Variablenname), ist es eine Deklaration.
        if (Current.Kind != HelixTokenKind.Identifier) return false;
        int offset = 0;
        if (Peek(offset).Kind != HelixTokenKind.Identifier) return false;
        offset++;
        while (Peek(offset).Kind == HelixTokenKind.Dot
               && Peek(offset + 1).Kind == HelixTokenKind.Identifier)
        {
            offset += 2;
        }
        // Optional generische Argumente "<...>".
        offset = SkipGenerics(offset);
        // Optionaler Array-Suffix "[]".
        if (Peek(offset).Kind == HelixTokenKind.LBracket && Peek(offset + 1).Kind == HelixTokenKind.RBracket)
        {
            offset += 2;
        }
        // Optionaler Nullable-Suffix "?".
        if (Peek(offset).Kind == HelixTokenKind.Question)
        {
            offset++;
        }
        return Peek(offset).Kind == HelixTokenKind.Identifier;
    }

    /// <summary>Überspringt eine generische Argumentliste "&lt;...&gt;" im Tokenstrom (Lookahead).</summary>
    private int SkipGenerics(int offset)
    {
        if (Peek(offset).Kind != HelixTokenKind.Lt) return offset;
        int depth = 0;
        while (Peek(offset).Kind != HelixTokenKind.EndOfFile)
        {
            var kind = Peek(offset).Kind;
            if (kind == HelixTokenKind.Lt) depth++;
            else if (kind == HelixTokenKind.Gt)
            {
                depth--;
                if (depth == 0) return offset + 1;
            }
            offset++;
        }
        return offset;
    }

    /// <summary>Erkennt "(Typ) ausdruck" gegen "(ausdruck)" per Zwei-Token-Blick.</summary>
    private bool IsCastStart()
    {
        var t1 = Peek(1);
        bool t1IsType = t1.Kind == HelixTokenKind.Identifier || (t1.IsPrimitiveTypeKeyword && t1.Kind != HelixTokenKind.VoidKw);
        if (!t1IsType) return false;
        return Peek(2).Kind == HelixTokenKind.RParen;
    }

    private HelixToken Current => _tokens[Math.Min(_index, _tokens.Count - 1)];

    private HelixToken Peek(int offset) => _tokens[Math.Min(_index + offset, _tokens.Count - 1)];

    /// <summary>Liefert das Token an der gegebenen Startposition (für Literale).</summary>
    private HelixToken CurrentAt(HelixToken start)
    {
        // Nach Advance() zeigt _index bereits auf das nächste Token;
        // das Start-Token finden wir über die Position im Tokenstrom.
        int idx = _tokens.IndexOf(start);
        return idx >= 0 ? _tokens[idx] : Current;
    }

    private HelixToken Advance()
    {
        var token = Current;
        if (_index < _tokens.Count - 1) _index++;
        return token;
    }

    private HelixToken Expect(HelixTokenKind kind, string what)
    {
        if (Current.Kind == kind) return Advance();
        Error($"'{what}' erwartet, aber '{Current.Text}' gefunden.", Current.Span);
        // Fehlerbehandlung mit Fortschritt: das unerwartete Token konsumieren,
        // damit äußere Schleifen niemals endlos laufen (Panic-Mode).
        return Advance();
    }

    private HelixToken Expect(HelixTokenKind kind)
    {
        if (Current.Kind == kind) return Advance();
        Error($"'{TokenText(kind)}' erwartet, aber '{Current.Text}' gefunden.", Current.Span);
        return Advance();
    }

    /// <summary>Ist das Token ein überladbarer Operator?</summary>
    private static bool IsOperatorToken(HelixTokenKind kind) => kind is
        HelixTokenKind.Plus or HelixTokenKind.Minus or HelixTokenKind.Star or HelixTokenKind.Slash
        or HelixTokenKind.Percent or HelixTokenKind.Eq or HelixTokenKind.Ne
        or HelixTokenKind.Lt or HelixTokenKind.Gt or HelixTokenKind.Le or HelixTokenKind.Ge
        or HelixTokenKind.Not or HelixTokenKind.Amp or HelixTokenKind.Pipe or HelixTokenKind.Caret
        or HelixTokenKind.Tilde or HelixTokenKind.PlusPlus or HelixTokenKind.MinusMinus;

    /// <summary>C#-ähnliche Metadatennamen für Operatoren (op_Addition, ...).</summary>
    private static string? OperatorMethodName(HelixTokenKind kind) => kind switch
    {
        HelixTokenKind.Plus => "op_Addition",
        HelixTokenKind.Minus => "op_Subtraction",     // 1 Parameter -> op_UnaryNegation (Binder)
        HelixTokenKind.Star => "op_Multiply",
        HelixTokenKind.Slash => "op_Division",
        HelixTokenKind.Percent => "op_Modulus",
        HelixTokenKind.Eq => "op_Equality",
        HelixTokenKind.Ne => "op_Inequality",
        HelixTokenKind.Lt => "op_LessThan",
        HelixTokenKind.Gt => "op_GreaterThan",
        HelixTokenKind.Le => "op_LessThanOrEqual",
        HelixTokenKind.Ge => "op_GreaterThanOrEqual",
        HelixTokenKind.Not => "op_LogicalNot",
        HelixTokenKind.Amp => "op_BitwiseAnd",
        HelixTokenKind.Pipe => "op_BitwiseOr",
        HelixTokenKind.Caret => "op_ExclusiveOr",
        HelixTokenKind.Tilde => "op_OnesComplement",
        HelixTokenKind.PlusPlus => "op_Increment",
        HelixTokenKind.MinusMinus => "op_Decrement",
        _ => null,
    };

    private HelixToken ExpectIdentifier(string what)
    {
        if (Current.Kind == HelixTokenKind.Identifier) return Advance();
        Error($"{what} erwartet, aber '{Current.Text}' gefunden.", Current.Span);
        // Auch Schlüsselwörter konsumieren (Panic-Mode), damit der Parser
        // nach einem Fehler garantiert weiterkommt.
        return Advance();
    }

    /// <summary>Überspringt eine balancierte {...}-Gruppe (Fehlerbehandlung).</summary>
    private void SkipBalanced()
    {
        int depth = 0;
        while (Current.Kind != HelixTokenKind.EndOfFile)
        {
            if (Current.Kind == HelixTokenKind.LBrace) depth++;
            else if (Current.Kind == HelixTokenKind.RBrace)
            {
                depth--;
                Advance();
                if (depth <= 0) return;
                continue;
            }
            Advance();
        }
    }

    private void Error(string message, SourceSpan span)
        => _diagnostics.Add(DiagnosticSeverity.Error, "HX1002", message, span);

    private SourceSpan Span(HelixToken token) => token.Span;

    private static string TokenText(HelixTokenKind kind) => kind switch
    {
        HelixTokenKind.LBrace => "{",
        HelixTokenKind.RBrace => "}",
        HelixTokenKind.LParen => "(",
        HelixTokenKind.RParen => ")",
        HelixTokenKind.Semicolon => ";",
        HelixTokenKind.Comma => ",",
        HelixTokenKind.Colon => ":",
        HelixTokenKind.Assign => "=",
        _ => kind.ToString(),
    };
}
