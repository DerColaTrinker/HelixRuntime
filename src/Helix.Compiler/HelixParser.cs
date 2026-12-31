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

    /// <summary>Parst einen einzelnen Ausdruck (für den Debugger-"print").</summary>
    public ExpressionSyntax ParseExpressionForDebug()
    {
        var expr = ParseExpression();
        return expr;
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
            ParseTopLevelMember(ns);
        }
    }

    private void ParseTopLevelMember(CompilationUnitSyntax unit)
    {
        if (Current.Kind == HelixTokenKind.NamespaceKw)
        {
            unit.Namespaces.Add(ParseNamespace());
            return;
        }
        unit.Classes.Add(ParseClass());
    }

    private void ParseTopLevelMember(NamespaceDeclarationSyntax ns)
    {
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
        ns.Classes.Add(ParseClass());
    }

    private ClassDeclarationSyntax ParseClass()
    {
        var start = Current;
        var classDecl = new ClassDeclarationSyntax();
        classDecl.Span = Span(start);
        ParseModifiers(classDecl.Modifiers);

        Expect(HelixTokenKind.ClassKw);
        classDecl.Name = ExpectIdentifier("Klassenname").Text;

        if (Current.Kind == HelixTokenKind.Colon)
        {
            Advance();
            classDecl.BaseName = ParseDottedName("Basisklassenname");
        }

        Expect(HelixTokenKind.LBrace);
        while (Current.Kind != HelixTokenKind.RBrace && Current.Kind != HelixTokenKind.EndOfFile)
        {
            ParseClassMember(classDecl);
        }
        Expect(HelixTokenKind.RBrace);
        return classDecl;
    }

    private void ParseClassMember(ClassDeclarationSyntax classDecl)
    {
        var start = Current;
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
            indexer.Modifiers.AddRange(modifiers);
            ParseIndexerParameters(indexer.IndexParameters);
            Expect(HelixTokenKind.RBracket);
            ParseAccessors(indexer);
            classDecl.Members.Add(indexer);
            return;
        }

        var nameToken = ExpectIdentifier("Membername");

        if (Current.Kind == HelixTokenKind.LParen)
        {
            // Methode oder Konstruktor
            if (nameToken.Text == classDecl.Name)
            {
                var ctor = ParseConstructor(nameToken, start);
                ctor.Modifiers.AddRange(modifiers);
                classDecl.Members.Add(ctor);
            }
            else
            {
                var method = ParseMethodRest(type, nameToken, start);
                method.Modifiers.AddRange(modifiers);
                classDecl.Members.Add(method);
            }
        }
        else if (Current.Kind == HelixTokenKind.LBrace)
        {
            // Property
            var prop = ParsePropertyRest(type, nameToken, start);
            prop.Modifiers.AddRange(modifiers);
            classDecl.Members.Add(prop);
        }
        else
        {
            // Felddeklaration: Der bereits gelesene Name ist der erste
            // Deklarator (weitere folgen nach Kommas).
            var field = new FieldDeclarationSyntax(type, Span(start));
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
                var type = ParseTypeSyntax();
                string name = ExpectIdentifier("Parametername").Text;
                parameters.Add(new ParameterSyntax(type, name, Span(start)));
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
                args.Add(ParseExpression());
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
            var stmt = ParseStatement();
            if (stmt != null) block.Statements.Add(stmt);
        }
        Expect(HelixTokenKind.RBrace);
        return block;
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

    private StatementSyntax ParseTry(HelixToken start)
    {
        Advance(); // try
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

        if (tryStmt.Catches.Count == 0)
        {
            Error("try erwartet mindestens eine catch-Klausel (finally wird in dieser Version nicht unterstützt).", Span(start));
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
        HelixTokenKind.Eq or HelixTokenKind.Ne => 3,
        HelixTokenKind.Lt or HelixTokenKind.Gt or HelixTokenKind.Le or HelixTokenKind.Ge => 4,
        HelixTokenKind.Plus or HelixTokenKind.Minus => 5,
        HelixTokenKind.Star or HelixTokenKind.Slash or HelixTokenKind.Percent => 6,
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
        _ => null,
    };

    private ExpressionSyntax ParseBinary(int minPrecedence)
    {
        var left = ParseUnary();
        while (true)
        {
            // Der is-Operator bindet wie die relationalen Operatoren.
            if (Current.Kind == HelixTokenKind.IsKw && minPrecedence <= 4)
            {
                Advance();
                var isType = ParseTypeSyntax(); // auch Primitive wie "is string"
                left = new IsExpressionSyntax(left, isType.Name + (isType.IsArray ? "[]" : ""), left.Span);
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
        return ParsePostfix();
    }

    private ExpressionSyntax ParsePostfix()
    {
        var expr = ParsePrimary();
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
                case HelixTokenKind.LParen:
                    {
                        Advance();
                        var invocation = new InvocationExpressionSyntax(expr, expr.Span);
                        foreach (var arg in ParseArguments()) invocation.Arguments.Add(arg);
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
            case HelixTokenKind.IntLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Int, CurrentAt(start).IntValue, "", Span(start));

            case HelixTokenKind.StringLiteral:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.String, 0, CurrentAt(start).StringValue, Span(start));

            case HelixTokenKind.TrueKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.True, 0, "", Span(start));

            case HelixTokenKind.FalseKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.False, 0, "", Span(start));

            case HelixTokenKind.NullKw:
                Advance();
                return new LiteralExpressionSyntax(LiteralKind.Null, 0, "", Span(start));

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
            case HelixTokenKind.BoolKw:
            case HelixTokenKind.StringKw:
            case HelixTokenKind.ObjectKw:
                Advance();
                return new IdentifierExpressionSyntax(CurrentAt(start).Text, Span(start));

            default:
                Error($"Ausdruck erwartet, aber '{Current.Text}' gefunden.", Current.Span);
                Advance(); // über das fehlerhafte Token hinweglesen
                return new LiteralExpressionSyntax(LiteralKind.Int, 0, "", Span(start));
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
        return new LiteralExpressionSyntax(LiteralKind.Null, 0, "", Span(start));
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
        else
        {
            name = ParseDottedName("Typname");
        }

        bool isArray = false;
        if (Current.Kind == HelixTokenKind.LBracket && Peek(1).Kind == HelixTokenKind.RBracket)
        {
            Advance(); Advance();
            isArray = true;
        }
        return new TypeSyntax(name, isArray, Span(start));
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
        or HelixTokenKind.SealedKw or HelixTokenKind.ReadOnlyKw or HelixTokenKind.ConstKw or HelixTokenKind.ExternKw;

    /// <summary>Steht hier der Anfang einer lokalen Variablendeklaration?</summary>
    private bool IsLocalDeclarationStart()
    {
        if (Current.Kind is HelixTokenKind.IntKw or HelixTokenKind.BoolKw or HelixTokenKind.StringKw or HelixTokenKind.ObjectKw)
            return true;
        if (Current.Kind == HelixTokenKind.Identifier)
        {
            var next = Peek(1);
            if (next.Kind == HelixTokenKind.Identifier) return true;
            if (next.Kind == HelixTokenKind.LBracket && Peek(2).Kind == HelixTokenKind.RBracket && Peek(3).Kind == HelixTokenKind.Identifier)
                return true;
        }
        return false;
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
