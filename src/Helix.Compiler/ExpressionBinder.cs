using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Der Ausdrucks-Binder bindet Methodenrümpfe: Anweisungen und Ausdrücke
/// werden auf Namen aufgelöst, typgeprüft und mit Symbolen annotiert
/// (BoundType/BoundSymbol auf den AST-Knoten). Der Emitter liest genau
/// diese Annotationen und erzeugt daraus den Bytecode.
///
/// Auflösungsreihenfolge für einfache Namen:
///   lokale Variablen/Parameter -> Felder/Properties (Instanz) -> statische
///   Member -> Typnamen -> Fehler.
/// </summary>
public sealed class ExpressionBinder
{
    private readonly HelixBinder _binder;
    private readonly DiagnosticBag _diag;

    public ExpressionBinder(HelixBinder binder, DiagnosticBag diagnostics)
    {
        _binder = binder;
        _diag = diagnostics;
    }

    // ==================================================================
    // Anweisungen
    // ==================================================================

    /// <summary>
    /// Bindet die foreach-Schleifenvariable: deklarierter Typ muss mit dem
    /// Elementtyp kompatibel sein (in beide Richtungen – C# castet implizit).
    /// </summary>
    private void BindForEachVariable(ForEachStatementSyntax foreachStmt, TypeSymbol elementTyp, BindingContext ctx)
    {
        // var in foreach: der Element-Typ wird übernommen ("foreach (var x in liste)").
        if (foreachStmt.VariableType.Name == "var")
        {
            var varSymbol = new LocalSymbol(foreachStmt.VariableName, elementTyp, ctx.NextSlot++);
            ctx.DeclareLocal(varSymbol);
            foreachStmt.BoundVariable = varSymbol;
            return;
        }

        // Über ResolveTypeInContext: Typparameter der umgebenden generischen
        // Klasse auflösen ("foreach (T x in quelle)" in List<T>).
        var varType = ResolveTypeInContext(foreachStmt.VariableType, ctx, foreachStmt.Span);
        if (varType is null) return;

        if (ConversionCost(elementTyp, varType) >= 0)
        {
            foreachStmt.NeedsCast = elementTyp.FullName != varType.FullName;
        }
        else if (ConversionCost(varType, elementTyp) >= 0)
        {
            foreachStmt.NeedsCast = false;
        }
        else
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2149",
                $"Die Schleifenvariable '{varType.FullName}' passt nicht zum Elementtyp '{elementTyp.FullName}'.",
                foreachStmt.Span);
            return;
        }

        int slot = ctx.NextSlot++;
        var symbol = new LocalSymbol(foreachStmt.VariableName, varType, slot);
        ctx.DeclareLocal(symbol);
        foreachStmt.BoundVariable = symbol;
    }

    /// <summary>Der innerste Namespace des aktuellen Kontexts (für Typauflösung).</summary>
    private string CurrentNamespace(BindingContext ctx)
        => ctx.NamespaceChain.Count > 0 ? ctx.NamespaceChain[0] : "";

    /// <summary>
    /// Löst eine geschriebene Typangabe im Kontext der aktuellen Methode auf –
    /// inklusive Typparametern der umgebenden generischen Klasse ("T", "K[]").
    /// </summary>
    private TypeSymbol? ResolveTypeInContext(TypeSyntax type, BindingContext ctx, SourceSpan span)
    {
        string written = type.WrittenName;
        string kern = written.EndsWith("[]") ? written[..^2] : written;
        if (ctx.CurrentType?.IsGenericDefinition == true)
        {
            var tp = ctx.CurrentType.GenericParameters.FirstOrDefault(p => p.Name == kern);
            if (tp != null)
            {
                return written.EndsWith("[]") ? TypeSymbol.ArrayType(written, tp) : tp;
            }
        }
        return _binder.ResolveTypeSyntax(type, CurrentNamespace(ctx), ctx.Usings, span);
    }

    public void BindStatement(StatementSyntax statement, BindingContext ctx)
    {
        switch (statement)
        {
            case BlockSyntax block:
                {
                    // Blöcke haben eigenen Geltungsbereich: Deklarationen darin
                    // "verfallen" am Blockende.
                    var snapshot = ctx.SnapshotLocals();
                    foreach (var child in block.Statements) BindStatement(child, ctx);
                    ctx.RestoreLocals(snapshot);
                    break;
                }

            case LocalDeclarationStatementSyntax local:
                BindLocalDeclaration(local, ctx);
                break;

            case ExpressionStatementSyntax exprStmt:
                BindExpression(exprStmt.Expression, ctx);
                // Eine bloße Methoden-Referenz ohne Aufruf ist ein Fehler
                // (Aufrufe und new-Ausdrücke tragen selbst eine Methode als
                // BoundSymbol und sind natürlich erlaubt).
                if (exprStmt.Expression is not (InvocationExpressionSyntax or NewObjectExpressionSyntax)
                    && exprStmt.Expression.BoundSymbol is MethodSymbol)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2050",
                        "Diese Methode muss aufgerufen werden (Klammern fehlen?).", exprStmt.Span);
                }
                break;

            case IfStatementSyntax ifStmt:
                RequireBool(ifStmt.Condition, ctx, "if-Bedingung");
                // is-Muster: "if (x is Hund h)" — die Muster-Variable wird im
                // Then-Zweig sichtbar (Deklaration nach der Bedingungs-Bindung).
                if (ifStmt.Condition is IsExpressionSyntax isMuster
                    && isMuster.PatternName != null && isMuster.BoundTargetType != null)
                {
                    var musterSlot = ctx.NextSlot++;
                    var musterSymbol = new LocalSymbol(isMuster.PatternName, isMuster.BoundTargetType, musterSlot);
                    ctx.DeclareLocal(musterSymbol);
                    ifStmt.BoundPatternSymbol = musterSymbol;
                }
                BindStatement(ifStmt.Then, ctx);
                if (ifStmt.Else != null) BindStatement(ifStmt.Else, ctx);
                break;

            case WhileStatementSyntax whileStmt:
                RequireBool(whileStmt.Condition, ctx, "while-Bedingung");
                ctx.LoopDepth++;
                BindStatement(whileStmt.Body, ctx);
                ctx.LoopDepth--;
                break;

            case DoWhileStatementSyntax doWhileStmt:
                ctx.LoopDepth++;
                BindStatement(doWhileStmt.Body, ctx);
                ctx.LoopDepth--;
                RequireBool(doWhileStmt.Condition, ctx, "do/while-Bedingung");
                break;

            case ForStatementSyntax forStmt:
                {
                    var snapshot = ctx.SnapshotLocals();
                    if (forStmt.Initializer != null) BindStatement(forStmt.Initializer, ctx);
                    if (forStmt.Condition != null) RequireBool(forStmt.Condition, ctx, "for-Bedingung");
                    if (forStmt.Update != null) BindExpression(forStmt.Update, ctx);
                    ctx.LoopDepth++;
                    BindStatement(forStmt.Body, ctx);
                    ctx.LoopDepth--;
                    ctx.RestoreLocals(snapshot); // die Schleifenvariable verfällt
                    break;
                }

            case ReturnStatementSyntax returnStmt:
                BindReturn(returnStmt, ctx);
                break;

            case BreakStatementSyntax:
                if (ctx.LoopDepth == 0 && ctx.SwitchDepth == 0)
                    _diag.Add(DiagnosticSeverity.Error, "HX2051", "'break' ist nur innerhalb einer Schleife oder eines switch erlaubt.", statement.Span);
                break;

            case ContinueStatementSyntax:
                if (ctx.LoopDepth == 0)
                    _diag.Add(DiagnosticSeverity.Error, "HX2052", "'continue' ist nur innerhalb einer Schleife erlaubt.", statement.Span);
                break;

            case YieldReturnStatementSyntax yieldReturn:
                if (!ctx.InIterator)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2196",
                        "'yield return' ist nur in Iterator-Methoden erlaubt (Rückgabetyp IEnumerable<T>/IEnumerator<T>).", statement.Span);
                    break;
                }
                ctx.HasYield = true;
                {
                    var valueType = BindExpression(yieldReturn.Expression, ctx);
                    TypeSymbol? elementTyp = HelixBinder.ElementTypeOf(ctx.CurrentMethod.ReturnType);
                    if (elementTyp != null && valueType.FullName != elementTyp.FullName)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2197",
                            $"'yield return' liefert '{valueType.FullName}', der Iterator erwartet '{elementTyp.FullName}'.", statement.Span);
                    }
                }
                break;

            case YieldBreakStatementSyntax:
                if (!ctx.InIterator)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2196",
                        "'yield break' ist nur in Iterator-Methoden erlaubt (Rückgabetyp IEnumerable<T>/IEnumerator<T>).", statement.Span);
                }
                break;

            case ThrowStatementSyntax throwStmt:
                {
                    var thrownType = BindExpression(throwStmt.Expression, ctx);
                    if (thrownType.Primitive != HelixPrimitiveKind.None)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2053",
                            "Nur Objekte von Exception-abgeleiteten Klassen können geworfen werden.", throwStmt.Span);
                    }
                    else if (_binder.ExceptionClass != null && !thrownType.DerivesFrom(_binder.ExceptionClass))
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2054",
                            $"Der Typ '{thrownType.FullName}' erbt nicht von System.Exception.", throwStmt.Span);
                    }
                    break;
                }

            case ForEachStatementSyntax foreachStmt:
                {
                    var collectionType = BindExpression(foreachStmt.Collection, ctx);

                    // Array: Elementtyp direkt.
                    if (collectionType.IsArray)
                    {
                        foreachStmt.IsArrayCollection = true;
                        BindForEachVariable(foreachStmt, collectionType.ElementType!, ctx);
                    }
                    else
                    {
                        // IEnumerable-artig: GetEnumerator() mit MoveNext/Current.
                        var getEnumerator = collectionType.GetMethodCandidates("GetEnumerator")
                            .FirstOrDefault(m => m.IsStatic == false && m.Parameters.Count == 0);
                        if (getEnumerator is null)
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2147",
                                $"'{collectionType.FullName}' hat kein GetEnumerator() und ist kein Array – foreach braucht beides.",
                                foreachStmt.Collection.Span);
                            break;
                        }
                        var enumeratorTyp = getEnumerator.ReturnType;
                        var moveNext = enumeratorTyp.GetMethodCandidates("MoveNext")
                            .FirstOrDefault(m => !m.IsStatic && m.Parameters.Count == 0
                                && m.ReturnType.Primitive == HelixPrimitiveKind.Bool);
                        var getCurrent = enumeratorTyp.FindProperty("Current");
                        if (moveNext is null || getCurrent is null || getCurrent.Getter is null)
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2148",
                                $"Der Enumerator '{enumeratorTyp.FullName}' braucht 'bool MoveNext()' und eine 'Current'-Property.",
                                foreachStmt.Collection.Span);
                            break;
                        }

                        foreachStmt.BoundGetEnumerator = getEnumerator;
                        foreachStmt.BoundMoveNext = moveNext;
                        foreachStmt.BoundGetCurrent = getCurrent.Getter;
                        BindForEachVariable(foreachStmt, getCurrent.Type, ctx);
                    }
                    ctx.LoopDepth++;
                    BindStatement(foreachStmt.Body, ctx);
                    ctx.LoopDepth--;
                    break;
                }

            case SwitchStatementSyntax switchStmt:
                {
                    var condType = BindExpression(switchStmt.Condition, ctx);
                    if (condType.Primitive is not (HelixPrimitiveKind.Int or HelixPrimitiveKind.Char
                        or HelixPrimitiveKind.Double or HelixPrimitiveKind.String) && !condType.IsEnum)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2130",
                            $"switch unterstützt int, char, double und string (ist '{condType.FullName}').",
                            switchStmt.Condition.Span);
                    }

                    bool sawDefault = false;
                    foreach (var section in switchStmt.Sections)
                    {
                        foreach (var label in section.Labels)
                        {
                            if (label.IsDefault)
                            {
                                if (sawDefault)
                                    _diag.Add(DiagnosticSeverity.Error, "HX2131",
                                        "Mehr als ein default-Fall im switch.", label.Span);
                                sawDefault = true;
                                continue;
                            }

                            var labelType = BindExpression(label.Value!, ctx);
                            bool istKonstante = label.Value is LiteralExpressionSyntax
                                || label.Value!.BoundSymbol is FieldSymbol { ConstValue: not null };
                            if (!istKonstante)
                            {
                                _diag.Add(DiagnosticSeverity.Error, "HX2132",
                                    "case-Labels brauchen Konstanten (Literal, const-Feld oder enum-Konstante).",
                                    label.Span);
                            }
                            if (ConversionCost(labelType, condType) < 0)
                            {
                                _diag.Add(DiagnosticSeverity.Error, "HX2133",
                                    $"Der case-Wert '{labelType.FullName}' passt nicht zum switch-Typ '{condType.FullName}'.",
                                    label.Span);
                            }
                        }

                        ctx.SwitchDepth++;
                        foreach (var stmt in section.Statements) BindStatement(stmt, ctx);
                        ctx.SwitchDepth--;
                    }
                    break;
                }

            case TryStatementSyntax tryStmt:
                BindStatement(tryStmt.Body, ctx);
                foreach (var catchClause in tryStmt.Catches)
                {
                    if (catchClause.CatchType != null)
                    {
                        var catchType = ResolveTypeInContext(catchClause.CatchType, ctx, catchClause.Span);
                        catchClause.BoundCatchType = catchType;
                        if (catchType != null && _binder.ExceptionClass != null && !catchType.DerivesFrom(_binder.ExceptionClass))
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2055",
                                $"catch kann nur Exception-abgeleitete Typen fangen, nicht '{catchType.FullName}'.", catchClause.Span);
                        }
                    }
                    if (catchClause.VariableName != null)
                    {
                        int slot = ctx.NextSlot++;
                        var symbol = new LocalSymbol(catchClause.VariableName,
                            catchClause.CatchType != null
                                ? ResolveTypeInContext(catchClause.CatchType, ctx, catchClause.Span) ?? _binder.ObjectType
                                : _binder.ObjectType, slot);
                        if (!ctx.Locals.TryAdd(catchClause.VariableName, symbol))
                        {
                            _diag.Add(DiagnosticSeverity.Error, "HX2056",
                                $"Die Variable '{catchClause.VariableName}' existiert bereits.", catchClause.Span);
                        }
                        else
                        {
                            ctx.CurrentMethod.LocalNameList.Add((slot, catchClause.VariableName));
                        }
                        catchClause.BoundVariable = symbol;
                    }
                    BindStatement(catchClause.Body, ctx);
                }
                if (tryStmt.Finally != null)
                {
                    // Der finally-Block muss genauso gebunden werden wie der
                    // Rest – sonst emittiert der Emitter für seine Anweisungen
                    // nichts (sie haben keine Symbol-Annotationen).
                    BindStatement(tryStmt.Finally, ctx);
                }
                break;

            default:
                _diag.Add(DiagnosticSeverity.Error, "HX2057", "Unbekannte Anweisung.", statement.Span);
                break;
        }
    }

    private void BindLocalDeclaration(LocalDeclarationStatementSyntax local, BindingContext ctx)
    {
        // var: Typ-Inferenz vom Initializer (genau ein Declarator mit Wert).
        bool istVar = local.Type.Name == "var";
        TypeSymbol? type = null;
        if (!istVar)
        {
            type = ResolveTypeInContext(local.Type, ctx, local.Span);
            if (type is null) return;
            if (type.Primitive == HelixPrimitiveKind.Void)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2058", "Lokale Variablen können nicht vom Typ 'void' sein.", local.Span);
                return;
            }
        }
        else
        {
            if (local.Declarators.Count != 1 || local.Declarators[0].Initializer == null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2188",
                    "Eine 'var'-Variable braucht genau einen Declarator mit Initializer (der Typ wird daraus abgeleitet).",
                    local.Span);
                return;
            }
        }

        foreach (var declarator in local.Declarators)
        {
            if (ctx.Locals.ContainsKey(declarator.Name))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2059",
                    $"Die lokale Variable '{declarator.Name}' existiert bereits.", declarator.Span);
                continue;
            }

            TypeSymbol targetType;
            if (istVar)
            {
                // Inferenz: der Initializer bestimmt den Typ.
                var abgeleitet = BindExpression(declarator.Initializer!, ctx);
                if (abgeleitet.Primitive == HelixPrimitiveKind.Void)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2189",
                        "'var' kann nicht den Typ 'void' ableiten (der Ausdruck liefert keinen Wert).", declarator.Span);
                    return;
                }
                if (declarator.Initializer is LambdaExpressionSyntax || abgeleitet.IsDelegateType)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2190",
                        "'var' kann bei Lambda-Ausdrücken keinen Typ ableiten — gib den Delegattyp explizit an (z. B. 'Func<int, bool> f = ...').",
                        declarator.Span);
                    return;
                }
                if (IsNullLiteral(declarator.Initializer))
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2191",
                        "'var' kann aus 'null' keinen Typ ableiten — gib den Typ explizit an.", declarator.Span);
                    return;
                }
                targetType = abgeleitet;
            }
            else
            {
                targetType = type!;
                if (declarator.Initializer != null)
                {
                    var initType = BindExpression(declarator.Initializer, ctx);
                    RequireConvertible(initType, targetType, declarator.Initializer, ctx,
                        $"Der Wert kann nicht dem Typ '{targetType.FullName}' zugewiesen werden.");
                }
            }

            var slot = ctx.NextSlot++;
            var symbol = new LocalSymbol(declarator.Name, targetType, slot);
            ctx.DeclareLocal(symbol);
            declarator.BoundSymbol = symbol;
        }
    }

    private void BindReturn(ReturnStatementSyntax returnStmt, BindingContext ctx)
    {
        if (ctx.InIterator && returnStmt.Expression != null)
        {
            // HX2200 wird im Nachlauf gemeldet (BindMethodBody) — ein yield
            // kann auch NACH dem return stehen, IsIterator steht dann noch
            // nicht fest.
            ctx.IteratorReturnWithValue = true;
            ctx.IteratorReturnSpan = returnStmt.Span;
        }
        var method = ctx.CurrentMethod;
        if (method.IsStaticConstructor)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2060", "Ein statischer Konstruktor darf kein 'return' mit Wert haben.", returnStmt.Span);
        }
        if (returnStmt.Expression == null)
        {
            if (method.ReturnType.Primitive != HelixPrimitiveKind.Void && !method.IsConstructor && !method.IsStaticConstructor)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2061",
                    $"Die Methode '{method.Name}' muss einen Wert vom Typ '{method.ReturnType.FullName}' zurückgeben.", returnStmt.Span);
            }
            return;
        }

        var valueType = BindExpression(returnStmt.Expression, ctx);
        if (method.IsConstructor || method.IsStaticConstructor || method.ReturnType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2062",
                "Diese Methode darf keinen Wert zurückgeben ('return;' ohne Ausdruck).", returnStmt.Span);
            return;
        }
        RequireConvertible(valueType, method.ReturnType, returnStmt.Expression, ctx,
            $"Der Rückgabewert hat nicht den Typ '{method.ReturnType.FullName}'.");
    }

    private void RequireBool(ExpressionSyntax expr, BindingContext ctx, string what)
    {
        var type = BindExpression(expr, ctx);
        if (type.Primitive != HelixPrimitiveKind.Bool)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2063",
                $"Die {what} muss vom Typ 'bool' sein (ist '{type.FullName}').", expr.Span);
        }
    }

    // ==================================================================
    // Ausdrücke
    // ==================================================================

    public TypeSymbol BindExpression(ExpressionSyntax expr, BindingContext ctx)
    {
        var type = expr switch
        {
            LiteralExpressionSyntax literal => BindLiteral(literal),
            IdentifierExpressionSyntax identifier => BindIdentifier(identifier, ctx),
            ThisExpressionSyntax => BindThis(expr, ctx),
            BaseExpressionSyntax => BindBase(expr, ctx),
            UnaryExpressionSyntax unary => BindUnary(unary, ctx),
            BinaryExpressionSyntax binary => BindBinary(binary, ctx),
            TernaryExpressionSyntax ternary => BindTernary(ternary, ctx),
            AssignmentExpressionSyntax assignment => BindAssignment(assignment, ctx),
            PostfixExpressionSyntax postfix => BindPostfix(postfix, ctx),
            InvocationExpressionSyntax invocation => BindInvocation(invocation, ctx),
            MemberAccessExpressionSyntax memberAccess => BindMemberAccess(memberAccess, ctx),
            ElementAccessExpressionSyntax elementAccess => BindElementAccess(elementAccess, ctx),
            LambdaExpressionSyntax lambda => BindLambdaPlaceholder(lambda, ctx),
            OutArgumentSyntax outArg => BindOutArgument(outArg, ctx),
            NewObjectExpressionSyntax newObject => BindNewObject(newObject, ctx),
            ArrayCreationExpressionSyntax arrayCreation => BindArrayCreation(arrayCreation, ctx),
            CastExpressionSyntax cast => BindCast(cast, ctx),
            IsExpressionSyntax isExpr => BindIs(isExpr, ctx),
            ParenthesizedExpressionSyntax paren => BindExpression(paren.Inner, ctx),
            _ => ErrorType(expr, "Unbekannter Ausdruck."),
        };

        expr.BoundType = type;
        return type;
    }

    private TypeSymbol BindLiteral(LiteralExpressionSyntax literal) => literal.Kind switch
    {
        LiteralKind.Int => _binder.IntType,
        LiteralKind.Long => _binder.LongType,
        LiteralKind.Double => _binder.DoubleType,
        LiteralKind.Char => _binder.CharType,
        LiteralKind.String => _binder.StringType,
        LiteralKind.True or LiteralKind.False => _binder.BoolType,
        LiteralKind.Null => _binder.ObjectType,
        _ => _binder.ObjectType,
    };

    private TypeSymbol BindIdentifier(IdentifierExpressionSyntax identifier, BindingContext ctx)
    {
        // 1) Primitive als Typnamen (z. B. "int.Parse" oder "char.IsDigit").
        if (identifier.Name is "int" or "double" or "char" or "bool" or "string" or "object")
        {
            identifier.BoundSymbol = _binder.TryResolveTypeName(identifier.Name);
            return ErrorType(identifier, $"Der Typ '{identifier.Name}' kann nicht als Wert verwendet werden.");
        }

        // 2) Lokale Variablen und Parameter.
        if (ctx.Locals.TryGetValue(identifier.Name, out var local))
        {
            identifier.BoundSymbol = local;
            // Erfassbare Referenz benutzt: der Tail des Lambda-Bindens hebt
            // die Variable dann in die Display-Klasse (CapturedField).
            if (local.CapturedRef) local.CapturedUsed = true;
            return local.Type;
        }

        // 3) Instanz-Member (nur mit this verfügbar).
        if (ctx.HasThis)
        {
            var field = ctx.CurrentType.FindField(identifier.Name);
            if (field != null && CheckAccess(field, ctx, identifier.Span))
            {
                identifier.BoundSymbol = field;
                return field.Type;
            }
            var prop = ctx.CurrentType.FindProperty(identifier.Name);
            if (prop != null && !prop.IsIndexer && CheckAccess(prop, ctx, identifier.Span))
            {
                if (prop.Getter == null)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2064",
                        $"Die Property '{prop.Name}' hat keinen getter.", identifier.Span);
                    return _binder.ObjectType;
                }
                identifier.BoundSymbol = prop;
                return prop.Type;
            }
        }

        // 4) Statische Member.
        var staticField = ctx.CurrentType.FindField(identifier.Name);
        if (staticField != null && staticField.IsStatic && CheckAccess(staticField, ctx, identifier.Span))
        {
            identifier.BoundSymbol = staticField;
            return staticField.Type;
        }
        var staticProp = ctx.CurrentType.FindProperty(identifier.Name);
        if (staticProp != null && staticProp.IsIndexer == false && staticProp.Flags.HasFlag(MemberFlags.Static)
            && CheckAccess(staticProp, ctx, identifier.Span))
        {
            if (staticProp.Getter == null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2065",
                    $"Die Property '{staticProp.Name}' hat keinen getter.", identifier.Span);
                return _binder.ObjectType;
            }
            identifier.BoundSymbol = staticProp;
            return staticProp.Type;
        }

        // 5) Methodengruppe (für Delegat-Konvertierung: "v = Methode;").
        // Der Aufruf bleibt unverändert ("Methode()" wird in BindInvocation
        // behandelt, bevor diese Stelle erreicht wird).
        if (ctx.HasThis)
        {
            var instanceMethod = ctx.CurrentType.GetMethodCandidates(identifier.Name)
                .FirstOrDefault(m => !m.IsStatic && CheckAccess(m, ctx, identifier.Span));
            if (instanceMethod != null)
            {
                identifier.BoundSymbol = instanceMethod;
                return instanceMethod.ReturnType;
            }
        }
        var eigeneStatisch = ctx.CurrentType.GetMethodCandidates(identifier.Name)
            .FirstOrDefault(m => m.IsStatic && CheckAccess(m, ctx, identifier.Span));
        if (eigeneStatisch != null)
        {
            identifier.BoundSymbol = eigeneStatisch;
            return eigeneStatisch.ReturnType;
        }

        // 6) Typname (für statische Zugriffe).
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var type = _binder.ResolveWrittenName(identifier.Name, ns, usings);
        if (type != null)
        {
            identifier.BoundSymbol = type;
            return ErrorType(identifier, $"Der Typ '{type.FullName}' kann nicht als Wert verwendet werden.");
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2066",
            $"Der Name '{identifier.Name}' existiert in diesem Kontext nicht.", identifier.Span);
        return _binder.ObjectType;
    }

    private TypeSymbol BindThis(ExpressionSyntax expr, BindingContext ctx)
    {
        // Lambda-Körper mit erfasstem this: der Emitter liest this0 aus der
        // Display-Instanz (LdArg 0 + LdFld), nicht den eigenen this-Slot.
        if (expr is ThisExpressionSyntax thisExpr && ctx.ClosureThisField != null)
        {
            thisExpr.BoundCapturedField = ctx.ClosureThisField;
        }
        if (!ctx.HasThis)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2067",
                "'this' ist in statischen Methoden nicht verfügbar.", expr.Span);
        }

        // Brückenklassen-Methoden: this verhält sich wie der entsprechende
        // Primitive, damit Arithmetik und Vergleiche im Methodenrumpf
        // funktionieren (z. B. "this == 0" in Int32.ToString).
        if (ctx.CurrentType.FullName == "System.String") return _binder.StringType;
        if (ctx.CurrentType.FullName == "System.Int32") return _binder.IntType;
        if (ctx.CurrentType.FullName == "System.Double") return _binder.DoubleType;
        if (ctx.CurrentType.FullName == "System.Char") return _binder.CharType;
        if (ctx.CurrentType.FullName == "System.Boolean") return _binder.BoolType;
        if (ctx.CurrentType.FullName == "System.Int64") return _binder.LongType;
        if (ctx.CurrentType.FullName == "System.Byte") return _binder.ByteType;

        return ctx.CurrentType;
    }

    private TypeSymbol BindBase(ExpressionSyntax expr, BindingContext ctx)
    {
        if (ctx.InLambdaBody)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2180",
                "'base' ist in Lambda-Körpern nicht unterstützt — nutze eine benannte Methode.", expr.Span);
        }
        if (!ctx.HasThis)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2068",
                "'base' ist in statischen Methoden nicht verfügbar.", expr.Span);
        }
        if (ctx.CurrentType.BaseType is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2069",
                $"'{ctx.CurrentType.FullName}' hat keine Basisklasse.", expr.Span);
        }
        return ctx.CurrentType.BaseType ?? ctx.CurrentType;
    }

    private TypeSymbol BindUnary(UnaryExpressionSyntax unary, BindingContext ctx)
    {
        var operandType = BindExpression(unary.Operand, ctx);
        switch (unary.Op)
        {
            case UnaryOperatorKind.Not:
                if (operandType.Primitive != HelixPrimitiveKind.Bool)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2070",
                        $"Der Operator '!' braucht einen bool-Operanden (ist '{operandType.FullName}').", unary.Span);
                }
                return _binder.BoolType;
            case UnaryOperatorKind.Minus:
                if (operandType.Primitive == HelixPrimitiveKind.Double) return _binder.DoubleType;
                if (operandType.Primitive == HelixPrimitiveKind.Long) return _binder.LongType;
                if (operandType.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Char)
                    return _binder.IntType;
                _diag.Add(DiagnosticSeverity.Error, "HX2071",
                    $"Der Operator '-' braucht einen numerischen Operanden (ist '{operandType.FullName}').", unary.Span);
                return _binder.IntType;
            case UnaryOperatorKind.Tilde:
                // ~x dreht alle Bits um. long bleibt long, all Ganzzahlige wird int.
                if (operandType.Primitive == HelixPrimitiveKind.Long) return _binder.LongType;
                if (operandType.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Byte
                    or HelixPrimitiveKind.Char)
                    return _binder.IntType;
                _diag.Add(DiagnosticSeverity.Error, "HX2158",
                    $"Der Operator '~' braucht einen ganzzahligen Operanden (ist '{operandType.FullName}').", unary.Span);
                return _binder.IntType;
        }
        return _binder.ObjectType;
    }

    private TypeSymbol BindBinary(BinaryExpressionSyntax binary, BindingContext ctx)
    {
        var left = BindExpression(binary.Left, ctx);
        var right = BindExpression(binary.Right, ctx);

        switch (binary.Op)
        {
            case BinaryOperatorKind.OrOr:
            case BinaryOperatorKind.AndAnd:
                RequireBoolType(left, "||/&&", binary.Left.Span);
                RequireBoolType(right, "||/&&", binary.Right.Span);
                return _binder.BoolType;

            case BinaryOperatorKind.NullCoalescing:
                // "links ?? rechts": Das Ergebnis hat den Typ von links, wenn
                // rechts dorthin konvertierbar ist (der Null-Fall nimmt rechts).
                if (ConversionCost(right, left) >= 0) return left;
                if (ConversionCost(left, right) >= 0) return right;
                _diag.Add(DiagnosticSeverity.Error, "HX2193",
                    $"Die Typen '{left.FullName}' und '{right.FullName}' haben keinen gemeinsamen Typ für '??'.",
                    binary.Span);
                return left;

            case BinaryOperatorKind.Eq:
            case BinaryOperatorKind.Ne:
                // Überladene Operatoren haben Vorrang (wie in C#).
                if (left.IsClass || right.IsClass)
                {
                    var compareOp = ResolveOperatorOptional(binary, left, right, ctx,
                        binary.Op == BinaryOperatorKind.Eq ? "op_Equality" : "op_Inequality");
                    if (compareOp != null) return _binder.BoolType;
                }
                if (IsComparable(left, right)) return _binder.BoolType;
                _diag.Add(DiagnosticSeverity.Error, "HX2072",
                    $"Die Typen '{left.FullName}' und '{right.FullName}' können nicht verglichen werden.", binary.Span);
                return _binder.BoolType;

            case BinaryOperatorKind.Lt:
            case BinaryOperatorKind.Gt:
            case BinaryOperatorKind.Le:
            case BinaryOperatorKind.Ge:
                if (IsNumeric(left) && IsNumeric(right)) return _binder.BoolType;
                // Typparameter: dynamischer Vergleich (int/long/double/String).
                if (left.IsTypeParameter || right.IsTypeParameter) return _binder.BoolType;
                return ResolveOperator(binary, left, right, ctx, OpName(binary.Op));

            case BinaryOperatorKind.Add:
                // Typparameter: dynamische Semantik – die VM entscheidet zur
                // Laufzeit zwischen Arithmetik und Verkettung.
                if (left.IsTypeParameter || right.IsTypeParameter)
                {
                    if (left.Primitive == HelixPrimitiveKind.String || right.Primitive == HelixPrimitiveKind.String)
                        return _binder.StringType;
                    return left.IsTypeParameter ? left : right;
                }
                // String-Verkettung: wenn ein Operand ein String ist.
                if (left.Primitive == HelixPrimitiveKind.String || right.Primitive == HelixPrimitiveKind.String)
                {
                    if (right.Primitive == HelixPrimitiveKind.Void || left.Primitive == HelixPrimitiveKind.Void)
                        _diag.Add(DiagnosticSeverity.Error, "HX2074", "'void' kann nicht verkettet werden.", binary.Span);
                    return _binder.StringType;
                }
                if (IsNumeric(left) && IsNumeric(right)) return NumericResult(left, right, "+", binary.Span);
                return ResolveOperator(binary, left, right, ctx, "+");

            case BinaryOperatorKind.Sub:
            case BinaryOperatorKind.Mul:
            case BinaryOperatorKind.Div:
            case BinaryOperatorKind.Mod:
                // Typparameter: dynamische Arithmetik (die VM wählt int/long/double).
                if (left.IsTypeParameter || right.IsTypeParameter)
                    return left.IsTypeParameter ? left : right;
                if (IsNumeric(left) && IsNumeric(right)) return NumericResult(left, right, OpName(binary.Op), binary.Span);
                return ResolveOperator(binary, left, right, ctx, OpName(binary.Op));

            case BinaryOperatorKind.BitAnd:
            case BinaryOperatorKind.BitOr:
            case BinaryOperatorKind.BitXor:
                // Bitweise Operatoren: nur Ganzzahlen (int, long, byte, char).
                // Ergebnis: long, wenn ein Operand long ist, sonst int.
                if (IsIntegralType(left) && IsIntegralType(right))
                {
                    if (left.Primitive == HelixPrimitiveKind.Long || right.Primitive == HelixPrimitiveKind.Long)
                        return _binder.LongType;
                    return _binder.IntType;
                }
                // Nutzerdefinierte Operatoren (op_BitwiseAnd/Or/ExclusiveOr).
                {
                    string bitName = binary.Op switch
                    {
                        BinaryOperatorKind.BitAnd => "op_BitwiseAnd",
                        BinaryOperatorKind.BitOr => "op_BitwiseOr",
                        _ => "op_ExclusiveOr",
                    };
                    foreach (var owner in new[] { left, right })
                    {
                        if (!owner.IsClass) continue;
                        var candidates = owner.GetMethodCandidates(bitName).ToList();
                        if (candidates.Count == 0) continue;
                        var best = ResolveMethodOverload(candidates,
                            new List<TypeSymbol> { left, right }, binary.Span, bitName);
                        if (best != null)
                        {
                            binary.BoundOperator = best;
                            return best.ReturnType;
                        }
                    }
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2159",
                    $"Der Operator '{OpName(binary.Op)}' braucht ganzzahlige Operanden ('{left.FullName}', '{right.FullName}').",
                    binary.Span);
                return _binder.IntType;

            case BinaryOperatorKind.Shl:
            case BinaryOperatorKind.Shr:
                // Verschiebung: linker Operand ganzzahlig, rechter gibt die
                // Breite an. Ergebnis folgt dem linken Operanden (long bleibt long).
                if (IsIntegralType(left) && IsIntegralType(right))
                    return left.Primitive == HelixPrimitiveKind.Long ? _binder.LongType : _binder.IntType;
                // Nutzerdefinierte Operatoren: op_LeftShift/op_RightShift
                // (der Aufrufer-Typ muss die Klasse sein — der linke Operand).
                if (left.IsClass)
                {
                    var shiftCandidates = left.GetMethodCandidates(
                        binary.Op == BinaryOperatorKind.Shl ? "op_LeftShift" : "op_RightShift").ToList();
                    if (shiftCandidates.Count > 0)
                    {
                        var shiftBest = ResolveMethodOverload(shiftCandidates,
                            new List<TypeSymbol> { left, right }, binary.Span, "op_Shift");
                        if (shiftBest != null)
                        {
                            binary.BoundOperator = shiftBest;
                            return shiftBest.ReturnType;
                        }
                    }
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2159",
                    $"Der Operator '{OpName(binary.Op)}' braucht ganzzahlige Operanden ('{left.FullName}', '{right.FullName}').",
                    binary.Span);
                return _binder.IntType;

        }
        return _binder.ObjectType;
    }

    /// <summary>Operator-Suche ohne Fehlermeldung (für ==/!= mit Referenz-Fallback).</summary>
    private MethodSymbol? ResolveOperatorOptional(BinaryExpressionSyntax binary, TypeSymbol left, TypeSymbol right,
        BindingContext ctx, string metadatenName)
    {
        foreach (var owner in new[] { left, right })
        {
            if (!owner.IsClass) continue;
            var candidates = owner.GetMethodCandidates(metadatenName).ToList();
            if (candidates.Count == 0) continue;
            var best = ResolveMethodOverload(candidates, new List<TypeSymbol> { left, right }, binary.Span, metadatenName);
            if (best != null)
            {
                binary.BoundOperator = best;
                return best;
            }
        }
        return null;
    }

    /// <summary>
    /// Sucht eine überladene Operator-Methode (op_Addition, ...) am linken,
    /// dann am rechten Operandentyp. Gibt den Rückgabetyp zurück oder meldet
    /// einen Fehler, wenn es keinen Operator gibt.
    /// </summary>
    private TypeSymbol ResolveOperator(BinaryExpressionSyntax binary, TypeSymbol left, TypeSymbol right,
        BindingContext ctx, string opText)
    {
        string metadatenName = opText switch
        {
            "+" => "op_Addition",
            "-" => "op_Subtraction",
            "*" => "op_Multiply",
            "/" => "op_Division",
            "%" => "op_Modulus",
            "==" => "op_Equality",
            "!=" => "op_Inequality",
            "<" => "op_LessThan",
            ">" => "op_GreaterThan",
            "<=" => "op_LessThanOrEqual",
            ">=" => "op_GreaterThanOrEqual",
            _ => "",
        };

        foreach (var owner in new[] { left, right })
        {
            if (!owner.IsClass) continue;
            var candidates = owner.GetMethodCandidates(metadatenName).ToList();
            if (candidates.Count == 0) continue;

            var argTypes = new List<TypeSymbol> { left, right };
            var best = ResolveMethodOverload(candidates, argTypes, binary.Span, opText);
            if (best != null)
            {
                binary.BoundOperator = best;
                return best.ReturnType;
            }
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2135",
            $"Der Operator '{opText}' ist für '{left.FullName}' und '{right.FullName}' nicht definiert.",
            binary.Span);
        return _binder.ObjectType;
    }

    /// <summary>Gehört der Typ zu den Zahlen (int, double, char)?</summary>
    private static bool IsNumeric(TypeSymbol type)
        => type.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Long
           or HelixPrimitiveKind.Byte or HelixPrimitiveKind.Double or HelixPrimitiveKind.Char;

    /// <summary>Ganzzahlig für bitweise Operatoren: int, long, byte, char (kein bool/double).</summary>
    private static bool IsIntegralType(TypeSymbol type)
        => type.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Long
           or HelixPrimitiveKind.Byte or HelixPrimitiveKind.Char;

    /// <summary>
    /// Ergebnis-Typ einer arithmetischen Operation (C#-Regeln):
    ///   double beteiligt -> double; char/char -> int (C# hat keine char-Arithmetik);
    ///   sonst int. char mit int -> int.
    /// </summary>
    private TypeSymbol NumericResult(TypeSymbol left, TypeSymbol right, string op, SourceSpan span)
    {
        if (!IsNumeric(left) || !IsNumeric(right))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2122",
                $"Der Operator '{op}' braucht zwei Zahlen (ist '{left.FullName}' und '{right.FullName}').", span);
            return _binder.IntType;
        }
        if (left.Primitive == HelixPrimitiveKind.Double || right.Primitive == HelixPrimitiveKind.Double)
            return _binder.DoubleType;
        if (left.Primitive == HelixPrimitiveKind.Long || right.Primitive == HelixPrimitiveKind.Long)
            return _binder.LongType;
        return _binder.IntType;
    }

    private TypeSymbol BindTernary(TernaryExpressionSyntax ternary, BindingContext ctx)
    {
        RequireBool(ternary.Condition, ctx, "Bedingung");
        var trueType = BindExpression(ternary.WhenTrue, ctx);
        var falseType = BindExpression(ternary.WhenFalse, ctx);

        if (trueType.FullName == falseType.FullName) return trueType;
        if (IsConvertible(falseType, trueType)) return trueType;
        if (IsConvertible(trueType, falseType)) return falseType;
        // Numerische Mischformen: double gewinnt, sonst int (char promoted).
        if (IsNumeric(trueType) && IsNumeric(falseType))
            return trueType.Primitive == HelixPrimitiveKind.Double || falseType.Primitive == HelixPrimitiveKind.Double
                ? _binder.DoubleType
                : _binder.IntType;
        if (trueType.Primitive != HelixPrimitiveKind.None && falseType.Primitive != HelixPrimitiveKind.None)
            return _binder.ObjectType; // z. B. int/bool -> object

        _diag.Add(DiagnosticSeverity.Error, "HX2075",
            $"Die Zweige des ternären Ausdrucks haben keinen gemeinsamen Typ ('{trueType.FullName}' vs. '{falseType.FullName}').",
            ternary.Span);
        return trueType;
    }

    // ------------------------------------------------------------------
    // Zuweisungen
    // ------------------------------------------------------------------

    private TypeSymbol BindAssignment(AssignmentExpressionSyntax assignment, BindingContext ctx)
    {
        var targetType = BindAssignmentTarget(assignment.Target, ctx);
        assignment.BoundSymbol = assignment.Target.BoundSymbol;
        assignment.Target.BoundType = targetType;

        bool isCompound = assignment.Op != AssignmentOperatorKind.Assign;

        if (isCompound)
        {
            if (assignment.Target.BoundSymbol is PropertySymbol prop && prop.Getter == null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2077",
                    $"Die Property '{prop.Name}' hat keinen getter (nötig für '{OpToken(assignment.Op)}').", assignment.Span);
            }
        }

        // Typ des rechten Werts bestimmen.
        TypeSymbol valueType;
        if (isCompound)
        {
            // value = target OP value  ->  Wert vom Zieltyp erwarten (mit Sonderfällen).
            if (targetType.Primitive == HelixPrimitiveKind.String)
            {
                var value = BindExpression(assignment.Value, ctx);
                if (value.Primitive == HelixPrimitiveKind.Void)
                    _diag.Add(DiagnosticSeverity.Error, "HX2078", "'void' kann nicht verkettet werden.", assignment.Value.Span);
                valueType = targetType;
            }
            else if (targetType.Primitive == HelixPrimitiveKind.Double)
            {
                var value = BindExpression(assignment.Value, ctx);
                if (!IsNumeric(value))
                    _diag.Add(DiagnosticSeverity.Error, "HX2122",
                        $"Der Operator '{OpToken(assignment.Op)}' braucht eine Zahl (ist '{value.FullName}').", assignment.Value.Span);
                valueType = targetType;
            }
            else
            {
                var value = BindExpression(assignment.Value, ctx);
                RequireIntType(value, OpToken(assignment.Op), assignment.Value.Span);
                valueType = targetType;
            }
        }
        else
        {
            var value = BindExpression(assignment.Value, ctx);
            RequireConvertible(value, targetType, assignment.Value, ctx,
                $"Der Wert vom Typ '{value.FullName}' kann nicht '{targetType.FullName}' zugewiesen werden.");
            valueType = targetType;
        }

        return valueType;
    }

    private TypeSymbol BindAssignmentTarget(ExpressionSyntax target, BindingContext ctx)
    {
        switch (target)
        {
            case IdentifierExpressionSyntax identifier:
                {
                    var type = BindIdentifier(identifier, ctx);
                    ValidateWritable(identifier.BoundSymbol, target.Span, ctx, identifier.Name);
                    return type;
                }
            case MemberAccessExpressionSyntax memberAccess:
                {
                    var type = BindMemberAccess(memberAccess, ctx, allowMethod: false);

                    // Get-only Auto-Property: Im Konstruktor der besitzenden
                    // Klasse darf zugewiesen werden – dann schreiben wir über
                    // das (readonly) Backing-Field, wie es C# auch macht.
                    if (memberAccess.BoundSymbol is PropertySymbol ctorProp
                        && ctorProp.Setter == null && ctorProp.BackingField != null
                        && ctx.CurrentMethod.IsConstructor && ctx.CurrentType == ctorProp.Owner)
                    {
                        memberAccess.BoundSymbol = ctorProp.BackingField;
                        memberAccess.BoundType = ctorProp.BackingField.Type;
                        return ctorProp.BackingField.Type;
                    }

                    if (memberAccess.BoundSymbol is BuiltinMemberSymbol)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2079",
                            "Eingebaute Member (z. B. string.Length) können nicht beschrieben werden.", target.Span);
                    }
                    if (memberAccess.BoundSymbol is PropertySymbol prop && prop.Setter == null)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2080",
                            prop.BackingField != null
                                ? $"Die Property '{prop.Name}' ist schreibgeschützt (nur im Konstruktor der eigenen Klasse zuweisbar)."
                                : $"Die Property '{prop.Name}' hat keinen setter.",
                            target.Span);
                    }
                    ValidateWritable(memberAccess.BoundSymbol, target.Span, ctx, memberAccess.MemberName);
                    return type;
                }
            case ElementAccessExpressionSyntax elementAccess:
                {
                    var type = BindElementAccess(elementAccess, ctx);
                    return type;
                }
            default:
                _diag.Add(DiagnosticSeverity.Error, "HX2081",
                    "Links einer Zuweisung muss eine Variable, ein Feld, eine Property oder ein Array-Element stehen.",
                    target.Span);
                return _binder.ObjectType;
        }
    }

    private void ValidateWritable(Symbol? symbol, SourceSpan span, BindingContext ctx, string name)
    {
        switch (symbol)
        {
            case FieldSymbol field:
                if (field.IsConst)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2082",
                        $"Das const-Feld '{name}' kann nicht zugewiesen werden.", span);
                }
                else if (field.IsReadOnly)
                {
                    bool inCtorOfOwner = (ctx.CurrentMethod.IsConstructor || ctx.CurrentMethod.IsStaticConstructor)
                                         && ctx.CurrentType == field.Owner;
                    if (!inCtorOfOwner)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2083",
                            $"Das readonly-Feld '{name}' kann nur im Konstruktor zugewiesen werden.", span);
                    }
                }
                if (field.IsStatic && !ctx.CurrentMethod.IsStatic && ctx.CurrentType != field.Owner)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2084",
                        $"Auf das statische Feld '{name}' kann nicht über eine Instanz zugegriffen werden.", span);
                }
                break;
        }
    }

    private TypeSymbol BindPostfix(PostfixExpressionSyntax postfix, BindingContext ctx)
    {
        string opText = postfix.Op == PostfixOperatorKind.Increment ? "++" : "--";

        // Nur einfache Ziele: lokale Variable, Parameter, Feld (nicht Property/Indexer).
        switch (postfix.Operand)
        {
            case IdentifierExpressionSyntax identifier:
                {
                    var type = BindIdentifier(identifier, ctx);
                    if (identifier.BoundSymbol is not (LocalSymbol or ParameterSymbol or FieldSymbol))
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2085",
                            $"'{identifier.Name}' kann nicht inkrementiert/dekrementiert werden.", postfix.Span);
                    }
                    if (type.Primitive == HelixPrimitiveKind.Double) return _binder.DoubleType;
                    RequireIntType(type, opText, postfix.Span);
                    return _binder.IntType;
                }
            case MemberAccessExpressionSyntax memberAccess:
                {
                    var type = BindMemberAccess(memberAccess, ctx, allowMethod: false);
                    if (memberAccess.BoundSymbol is not FieldSymbol)
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2086",
                            "'++'/'--' wird nur für Variablen und Felder unterstützt (nicht für Properties).", postfix.Span);
                    }
                    if (type.Primitive == HelixPrimitiveKind.Double) return _binder.DoubleType;
                    RequireIntType(type, opText, postfix.Span);
                    return _binder.IntType;
                }
            default:
                _diag.Add(DiagnosticSeverity.Error, "HX2087",
                    "'++'/'--' braucht eine Variable oder ein Feld als Ziel.", postfix.Span);
                return _binder.IntType;
        }
    }

    // ------------------------------------------------------------------
    // Aufrufe und Member-Zugriff
    // ------------------------------------------------------------------

    private TypeSymbol BindInvocation(InvocationExpressionSyntax invocation, BindingContext ctx)
    {
        var receiver = invocation.Receiver;

        // Fall A: Aufruf über Member-Zugriff (z. B. obj.Methode() oder Typ.Methode()).
        if (receiver is MemberAccessExpressionSyntax memberAccess)
        {
            var accessedType = BindMemberAccess(memberAccess, ctx, allowMethod: true);

            // Der Zugriff hat sich als punktierter Typname aufgelöst (z. B. System.Console).
            // Der Zugriff hat sich als punktierter Typname aufgelöst (z. B. System.Console).
            if (memberAccess.BoundSymbol is TypeSymbol typeFromDotted)
            {
                var staticMethod = typeFromDotted.GetMethodCandidates(memberAccess.MemberName)
                    .FirstOrDefault(m => m.IsStatic && CheckAccess(m, ctx, invocation.Span));
                if (staticMethod != null)
                {
                    ResolveOverloadAndSet(invocation, staticMethod, ctx);
                    return invocation.BoundType; // bereits substituiert
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2092",
                    $"'{typeFromDotted.FullName}' enthält keine passende statische Methode '{memberAccess.MemberName}'.",
                    invocation.Span);
                return _binder.ObjectType;
            }

            if (memberAccess.BoundSymbol is MethodSymbol method)
            {
                // Activator.CreateInstance<T>(...): Generics sind typgelöscht —
                // der Binder backt den vollen Typnamen als Literal ein und
                // bindet die Extern-Version (string, params object[]). Das
                // Ergebnis ist zur Laufzeit genau eine Instanz des Zieltyps,
                // deshalb gilt T als Ergebnis-Typ (kein Cast nötig).
                if (method.Owner.FullName == "System.Activator"
                    && method.Name == "CreateInstance"
                    && invocation.TypeArguments.Count == 1)
                {
                    var (activatorNs, activatorUsings) = _binder.GetFileScopeForContext(ctx);
                    var targetType = _binder.ResolveTypeSyntax(
                        invocation.TypeArguments[0], activatorNs, activatorUsings, invocation.Span);
                    if (targetType is null) { return _binder.ObjectType; }
                    if (targetType.IsTypeParameter || targetType.Primitive != HelixPrimitiveKind.None
                        || targetType.FullName == "string")
                    {
                        _diag.Add(DiagnosticSeverity.Error, "HX2201",
                            $"CreateInstance<{targetType.FullName}>() braucht einen konkreten Klassen-Typ — Typparameter und Primitive können nicht instanziiert werden (Generics sind typgelöscht).",
                            invocation.Span);
                        return _binder.ObjectType;
                    }
                    invocation.TypeArguments.Clear();
                    invocation.Arguments.Insert(0, new LiteralExpressionSyntax(
                        LiteralKind.String, 0, 0, '\0', targetType.FullName, invocation.Span));
                    ResolveOverloadAndSet(invocation, method, ctx);
                    invocation.BoundType = targetType;
                    return targetType;
                }

                // Extension-Aufruf: Der Empfänger wird zum Argument 0 —
                // "liste.Wo(p)" bindet wie "Wo(liste, p)" (statisches Lowering).
                if (memberAccess.BoundViaExtension && !invocation.ExtensionReceiverInserted)
                {
                    invocation.ExtensionReceiverInserted = true;
                    invocation.Arguments.Insert(0, memberAccess.Receiver);
                }
                ResolveOverloadAndSet(invocation, method, ctx, memberAccess.BoundExtensionMap);
                return invocation.BoundType; // bereits substituiert
            }
            if (memberAccess.BoundSymbol is BuiltinMemberSymbol builtin)
            {
                // Eingebaute Member sind nur Array-Length – nicht aufrufbar.
                _diag.Add(DiagnosticSeverity.Error, "HX2089",
                    $"'{builtin.Name}' ist eine Property und kann nicht aufgerufen werden.", invocation.Span);
                return builtin.ReturnType;
            }
            if (memberAccess.BoundSymbol is PropertySymbol prop)
            {
                // Die Property ist kein Aufrufziel — eine Erweiterungsmethode
                // mit demselben Namen darf trotzdem greifen ("liste.Count()"
                // gegen die Count-Property, wie in C#).
                var (extNs2, extUsings2) = _binder.GetFileScopeForContext(ctx);
                var receiverType2 = memberAccess.Receiver.BoundType;
                if (receiverType2 != null)
                {
                    var extMethod2 = _binder.FindExtensionMethod(receiverType2, memberAccess.MemberName,
                        extNs2, extUsings2, out var extMap2);
                    if (extMethod2 != null)
                    {
                        memberAccess.BoundSymbol = extMethod2;
                        memberAccess.BoundViaExtension = true;
                        memberAccess.BoundExtensionMap = extMap2;
                        if (!invocation.ExtensionReceiverInserted)
                        {
                            invocation.ExtensionReceiverInserted = true;
                            invocation.Arguments.Insert(0, memberAccess.Receiver);
                        }
                        ResolveOverloadAndSet(invocation, extMethod2, ctx, extMap2);
                        return invocation.BoundType;
                    }
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2089",
                    $"Die Property '{prop.Name}' kann nicht aufgerufen werden.", invocation.Span);
                return _binder.ObjectType;
            }

            _diag.Add(DiagnosticSeverity.Error, "HX2090",
                $"'{memberAccess.MemberName}' ist keine Methode.", invocation.Span);
            return accessedType;
        }

        // Fall B: Statischer Aufruf über einen Typnamen oder Methoden der eigenen Klasse.
        if (receiver is IdentifierExpressionSyntax identifier)
        {
            // Erst als lokale Variable probieren (dann ist es kein Aufruf-Ziel).
            if (ctx.Locals.TryGetValue(identifier.Name, out var local))
            {
                // Delegat-Lokale: "v(3, 7)" ruft den Delegaten auf.
                if (local.Type.IsDelegateType)
                {
                    var invokeLokal = FindInvokeSignature(local.Type);
                    if (invokeLokal != null)
                    {
                        identifier.BoundSymbol = local;
                        // Erfassbare Referenz benutzt (Delegat-Aufruf erfasst
                        // die Variable genauso wie ein normaler Zugriff).
                        if (local.CapturedRef) local.CapturedUsed = true;
                        ResolveOverloadAndSet(invocation, invokeLokal, ctx);
                        return invocation.BoundType;
                    }
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2091",
                    $"'{identifier.Name}' ist keine Methode und kann nicht aufgerufen werden.", invocation.Span);
                return local.Type;
            }

            // Delegat-Feld: "callback(x)" (implizit this).
            var delegateField = ctx.CurrentType.FindField(identifier.Name);
            if (delegateField != null && delegateField.Type.IsDelegateType && CheckAccess(delegateField, ctx, invocation.Span))
            {
                var invokeFeld = FindInvokeSignature(delegateField.Type);
                if (invokeFeld != null)
                {
                    identifier.BoundSymbol = delegateField;
                    ResolveOverloadAndSet(invocation, invokeFeld, ctx);
                    return invocation.BoundType;
                }
            }

            var (ns, usings) = _binder.GetFileScopeForContext(ctx);
            var type = _binder.ResolveWrittenName(identifier.Name, ns, usings);
            if (type != null)
            {
                identifier.BoundSymbol = type;
                // Primitive: statische Member liegen in der Brückenklasse der BCL.
                var lookupType = ResolveLookupType(type);
                if (lookupType is null)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2092",
                        $"Für '{identifier.Name}' wurde keine Brückenklasse gefunden (BCL fehlt?).", invocation.Span);
                    return _binder.ObjectType;
                }
                var staticMethod = lookupType.GetMethodCandidates(identifier.Name)
                    .FirstOrDefault(m => m.IsStatic && CheckAccess(m, ctx, invocation.Span));
                if (staticMethod != null)
                {
                    ResolveOverloadAndSet(invocation, staticMethod, ctx);
                    return invocation.BoundType; // bereits substituiert
                }
                _diag.Add(DiagnosticSeverity.Error, "HX2092",
                    $"'{lookupType.FullName}' enthält keine passende statische Methode '{identifier.Name}'.", invocation.Span);
                return _binder.ObjectType;
            }

            // Unqualifizierter Aufruf innerhalb der eigenen Klasse:
            // erst Instanzmethoden (implizit this), dann statische.
            if (ctx.HasThis)
            {
                var instanceMethod = ctx.CurrentType.GetMethodCandidates(identifier.Name)
                    .FirstOrDefault(m => !m.IsStatic && CheckAccess(m, ctx, invocation.Span));
                if (instanceMethod != null)
                {
                    ResolveOverloadAndSet(invocation, instanceMethod, ctx);
                    invocation.BoundImplicitThisCall = true;
                    return invocation.BoundType; // bereits substituiert
                }
            }
            var ownStatic = ctx.CurrentType.GetMethodCandidates(identifier.Name)
                .FirstOrDefault(m => m.IsStatic && CheckAccess(m, ctx, invocation.Span));
            if (ownStatic != null)
            {
                ResolveOverloadAndSet(invocation, ownStatic, ctx);
                return invocation.BoundType; // bereits substituiert
            }
        }

        // Fall C: Delegat-Aufruf über einen Ausdruck ("liste[0](7, 1)").
        var receiverType = BindExpression(receiver, ctx);
        if (receiverType.IsDelegateType)
        {
            var invokeExpression = FindInvokeSignature(receiverType);
            if (invokeExpression != null)
            {
                ResolveOverloadAndSet(invocation, invokeExpression, ctx);
                return invocation.BoundType;
            }
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2093",
            "Dieser Ausdruck kann nicht aufgerufen werden.", invocation.Span);
        return _binder.ObjectType;
    }

    private void ResolveOverloadAndSet(InvocationExpressionSyntax invocation, MethodSymbol primary, BindingContext ctx,
        Dictionary<string, TypeSymbol>? classMap = null)
    {
        // Alle Überladungen desselben Namens sammeln (in der Besitzerklasse beginnend).
        var owner = primary.Owner;
        var candidates = owner.GetMethodCandidates(primary.Name)
            .Where(m => m.IsStatic == primary.IsStatic)
            .ToList();

        // Extension-Aufruf mit generischer extension-Klasse: die Kandidaten
        // mit der Empfänger-Map substituieren (T -> int), bevor die
        // Überladungsprüfung die Signaturen vergleicht.
        if (classMap != null && classMap.Count > 0)
        {
            candidates = candidates.Select(m => _binder.SubstituteReceiverArgs(m, classMap)).ToList();
        }

        var argTypes = invocation.Arguments.Select(a => BindExpression(a, ctx)).ToList();

        // Generische Methoden: Typparameter festlegen (explizit oder per
        // Inferenz), dann die Kandidaten instanziert prüfen.
        Dictionary<string, TypeSymbol>? substitution = null;
        if (candidates.Any(m => m.IsGenericMethod))
        {
            var generisch = candidates.First(m => m.IsGenericMethod);
            substitution = DetermineTypeArguments(invocation, generisch, argTypes, ctx);
            if (substitution != null)
            {
                candidates = candidates
                    .Select(m => m.IsGenericMethod ? InstantiateGenericMethod(m, substitution) : m)
                    .ToList();
            }
        }

        // Methodengruppen an Delegat-Parametern konvertieren – VOR der
        // Überladungsprüfung, damit die Kostenrechnung Delegattypen sieht
        // ("Anwenden(Werkzeuge.Max, 6, 7)" -> NewDelegate).
        // Bei LAMBDA-Argumenten mit mehreren Delegat-Überladungen
        // ("OrderBy(Func<T,int>)" vs. "OrderBy(Func<T,string>)") bindet die
        // Probe an den Kandidaten, dessen Signatur den Lambda-Körper ohne
        // Fehler annimmt; fehlgeschlagene Versuche werden verworfen.
        bool lambdaBound = false;
        foreach (var candidate in candidates)
        {
            for (int i = 0; i < Math.Min(candidate.Parameters.Count, invocation.Arguments.Count); i++)
            {
                var param = candidate.Parameters[i];
                var arg = invocation.Arguments[i];
                if (param.Type.IsDelegateType && arg.BoundSymbol is MethodSymbol group)
                {
                    ConvertMethodGroup(arg, group, param.Type);
                }
                else if (IsExpressionTreeType(param.Type) && arg is LambdaExpressionSyntax treeLambda
                         && !treeLambda.BoundAsDelegate && !treeLambda.BoundAsExpressionTree)
                {
                    BindLambdaAsExpressionTree(treeLambda, param.Type, ctx);
                }
                else if (arg is LambdaExpressionSyntax lambda && !lambda.BoundAsDelegate && !lambdaBound)
                {
                    int diagBeforeProbe = _diag.Items.Count;
                    BindLambdaAsDelegate(lambda, param.Type, ctx);
                    bool probeSucceeded = _diag.Items.Count == diagBeforeProbe;
                    while (_diag.Items.Count > diagBeforeProbe)
                    {
                        _diag.RemoveFrom(_diag.Items.Count - 1);
                    }
                    if (probeSucceeded)
                    {
                        lambdaBound = true; // die passende Überladung hat das Lambda
                    }
                    else
                    {
                        // Fehlgeschlagene Probe: die Bindung lösen, damit
                        // weitere Kandidaten versuchen dürfen.
                        lambda.BoundAsDelegate = false;
                        lambda.BoundSymbol = null;
                        lambda.BoundType = null;
                    }
                }
            }
        }

        // Argumenttypen neu lesen (Konvertierungen können BoundType geändert haben).
        argTypes = invocation.Arguments.Select(a => a.BoundType ?? _binder.ObjectType).ToList();

        var best = ResolveMethodOverload(candidates, argTypes, invocation.Span, primary.Name);
        if (best != null)
        {
            invocation.BoundSymbol = best;
            invocation.BoundIsBaseCall = ContainsBaseReceiver(invocation.Receiver);
            // Rückgabetyp substituieren: "T" -> konkretes Typargument.
            invocation.BoundType = substitution != null
                ? TypeSymbol.SubstituteType(best.ReturnType, substitution)
                : best.ReturnType;

            // Lambdas, die an keinen Delegat-Parameter gebunden wurden
            // (z. B. Parameter ist object), sind in v1 nicht nutzbar.
            foreach (var arg in invocation.Arguments)
            {
                if (arg is LambdaExpressionSyntax restLambda && !restLambda.BoundAsDelegate)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2163",
                        "Ein Lambda braucht einen Delegat-Zieltyp (z. B. Action oder Func<...>) — der Parameter ist hier kein Delegat.",
                        arg.Span);
                }
            }
        }
        else
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2094",
                $"Keine Methode '{primary.Name}' mit {argTypes.Count} passende(n) Argument(en) gefunden.", invocation.Span);
            invocation.BoundType = primary.ReturnType;
        }
    }

    /// <summary>
    /// Bestimmt die Typargumente einer generischen Methode: entweder explizit
    /// ("Max&lt;int&gt;(1, 2)") oder per Inferenz aus den Argumenttypen
    /// (ein Parameter vom Typ T und ein int-Argument -> T = int).
    /// </summary>
    private Dictionary<string, TypeSymbol>? DetermineTypeArguments(
        InvocationExpressionSyntax invocation, MethodSymbol method, List<TypeSymbol> argTypes, BindingContext ctx)
    {
        var map = new Dictionary<string, TypeSymbol>();
        var typparams = method.TypeParameters;

        // 1) Explizite Typargumente.
        if (invocation.TypeArguments.Count > 0)
        {
            if (invocation.TypeArguments.Count != typparams.Count)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2153",
                    $"Die generische Methode '{method.Name}' erwartet {typparams.Count} Typargument(e), aber {invocation.TypeArguments.Count} wurden angegeben.",
                    invocation.Span);
                return null;
            }
            var (ns, usings) = _binder.GetFileScopeForContext(ctx);
            for (int i = 0; i < typparams.Count; i++)
            {
                var typ = _binder.ResolveTypeSyntax(invocation.TypeArguments[i], ns, usings, invocation.Span);
                if (typ is null) return null;
                map[typparams[i]] = typ;
            }
            return map;
        }

        // 2) Inferenz: Typparameter-Stellen aus den Argumenttypen ableiten
        // (rekursiv: direkt, über Arrays und generische Instanzen; Typparameter
        // der UMGEBUNG fließen mit — "Sammle<E>(quelle)" mit Quelle
        // "IEnumerable<T>" bindet E an den Klassen-Typparameter T).
        int n = Math.Min(method.Parameters.Count, argTypes.Count);
        for (int i = 0; i < n; i++)
        {
            if (!Unify(method.Parameters[i].Type, argTypes[i], map, invocation))
            {
                return null;
            }
        }

        // 3) Unbestimmte Typparameter: Fehler (v1 kennt keine Constraints).
        foreach (string tp in typparams)
        {
            if (!map.ContainsKey(tp))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2155",
                    $"Das Typargument '{tp}' der generischen Methode '{method.Name}' konnte nicht abgeleitet werden – bitte explizit angeben: {method.Name}<{string.Join(", ", typparams)}>(...).",
                    invocation.Span);
                return null;
            }
        }
        return map;
    }

    /// <summary>
    /// Unifiziert einen Parameter-Typ gegen einen Argumenttyp und füllt die
    /// Typparameter-Map (rekursiv für Arrays und generische Instanzen).
    /// Liefert false bei widersprüchlichen Bindungen (Diagnose dann gemeldet).
    /// </summary>
    private bool Unify(TypeSymbol paramTyp, TypeSymbol argTyp,
        Dictionary<string, TypeSymbol> map, InvocationExpressionSyntax invocation)
    {
        // Typparameter-Stelle: direkt binden — auch an Typparameter der
        // umgebenden generischen Klasse (die fließen mit).
        if (paramTyp.IsTypeParameter)
        {
            if (map.TryGetValue(paramTyp.FullName, out var existing) && existing.FullName != argTyp.FullName)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2154",
                    $"Das Typargument '{paramTyp.FullName}' ist widersprüchlich: '{existing.FullName}' und '{argTyp.FullName}'.",
                    invocation.Span);
                return false;
            }
            map[paramTyp.FullName] = argTyp;
            return true;
        }
        // Arrays: Element-Typen unifizieren ("E[]" gegen "T[]").
        if (paramTyp.IsArray && argTyp.IsArray)
        {
            return Unify(paramTyp.ElementType!, argTyp.ElementType!, map, invocation);
        }
        // Generische Instanzen: Argumente paarweise unifizieren
        // ("IEnumerable<E>" gegen "IEnumerable<int>" -> E = int). Der
        // Basis-Namen-Vergleich statt Referenzgleichheit: Varianten
        // ("Func<T, TResult>" / "Func<T1, T2, TResult>") teilen sich einen
        // Definitions-Schlüssel, und dieselbe Instanz kann mehrfach gebaut sein.
        if (paramTyp.IsGenericInstance && argTyp.IsGenericInstance
            && GenericBase(paramTyp) == GenericBase(argTyp))
        {
            for (int k = 0; k < paramTyp.GenericArguments.Count; k++)
            {
                if (!Unify(paramTyp.GenericArguments[k], argTyp.GenericArguments[k], map, invocation))
                {
                    return false;
                }
            }
            return true;
        }
        // Der Argument-Typ ist die generische DEFINITION selbst (namensgleich
        // mit der Instanz, wenn beide denselben Typparameter-Namen tragen —
        // "IEnumerable<T>" als Empfänger-Typ): gegen ihre Typparameter
        // unifizieren ("IEnumerable<E>" -> E = T).
        if (paramTyp.IsGenericInstance && paramTyp.GenericDefinition != null
            && !argTyp.IsGenericInstance && argTyp.GenericDefinition == null
            && argTyp.GenericParameters.Count == paramTyp.GenericArguments.Count
            && GenericBase(paramTyp) == GenericBase(argTyp))
        {
            for (int k = 0; k < paramTyp.GenericArguments.Count; k++)
            {
                if (!Unify(paramTyp.GenericArguments[k], argTyp.GenericParameters[k], map, invocation))
                {
                    return false;
                }
            }
            return true;
        }
        // Keine Typparameter-Stelle: nichts zu binden (kein Fehler).
        return true;
    }

    /// <summary>Basis-Namen eines generischen Typs ("List<T>" -> "List").</summary>
    private static string GenericBase(TypeSymbol typ)
    {
        string name = typ.GenericDefinition?.FullName ?? typ.FullName;
        int lt = name.IndexOf('<');
        return lt > 0 ? name[..lt] : name;
    }

    /// <summary>
    /// Erzeugt eine instanzierte Kopie einer generischen Methode (Typparameter
    /// durch konkrete Typen ersetzt). Der Rumpf wird GETEILT – die VM ist
    /// dynamisch getypt, daher genügt ein einziger kompilierter Rumpf.
    /// </summary>
    private MethodSymbol InstantiateGenericMethod(MethodSymbol definition, Dictionary<string, TypeSymbol> map)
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
        instance.IsParams = definition.IsParams;
        instance.GenericDefinition = definition; // für Methoden-Referenzen
        return instance;
    }

    /// <summary>
    /// Wählt die beste Überladung: exakte Typübereinstimmung schlägt implizite
    /// Umwandlung. Berücksichtigt params-Arrays (Rest-Argumente) und optionale
    /// Parameter (fehlende Argumente mit Defaults).
    /// </summary>
    public MethodSymbol? ResolveMethodOverload(List<MethodSymbol> candidates, List<TypeSymbol> argTypes,
        SourceSpan span, string name)
    {
        MethodSymbol? best = null;
        int bestCost = int.MaxValue;
        int bestCount = 0;

        foreach (var candidate in candidates)
        {
            int fest = candidate.Parameters.Count;
            if (candidate.IsParams) fest--; // der params-Parameter sammelt den Rest

            int cost;
            if (candidate.IsParams)
            {
                // Feste Parameter müssen passen, der Rest landet im Array.
                if (argTypes.Count < fest) continue;
                cost = 0;
                bool fits = true;
                for (int i = 0; i < fest; i++)
                {
                    int c = ConversionCost(argTypes[i], candidate.Parameters[i].Type);
                    if (c < 0) { fits = false; break; }
                    cost += c;
                }
                // Rest-Argumente müssen in das Array-Element passen.
                var elementTyp = candidate.Parameters[^1].Type.ElementType;
                for (int i = fest; i < argTypes.Count && fits; i++)
                {
                    int c = ConversionCost(argTypes[i], elementTyp!);
                    if (c < 0) { fits = false; break; }
                    cost += c;
                }
                // C#-Tie-Break: die Normalform (leeres params-Array) verliert
                // gegen eine gleichwertige Überladung ohne params.
                if (fits && argTypes.Count == fest) { cost += 1; }
                if (!fits) continue;
            }
            else if (argTypes.Count <= fest && HasOptionalParameters(candidate, argTypes.Count))
            {
                // Optionale Parameter: feste Argumente müssen passen, der Rest
                // wird mit Defaults gefüllt.
                cost = 0;
                bool fits = true;
                for (int i = 0; i < argTypes.Count; i++)
                {
                    int c = ConversionCost(argTypes[i], candidate.Parameters[i].Type);
                    if (c < 0) { fits = false; break; }
                    cost += c;
                }
                if (!fits) continue;
            }
            else
            {
                if (candidate.Parameters.Count != argTypes.Count) continue;
                cost = 0;
                bool fits = true;
                for (int i = 0; i < argTypes.Count; i++)
                {
                    int c = ConversionCost(argTypes[i], candidate.Parameters[i].Type);
                    if (c < 0) { fits = false; break; }
                    cost += c;
                }
                if (!fits) continue;
            }

            if (cost < bestCost) { bestCost = cost; best = candidate; bestCount = 1; }
            else if (cost == bestCost) bestCount++;
        }

        if (bestCount > 1)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2095",
                $"Der Aufruf von '{name}' ist mehrdeutig.", span);
            return null;
        }
        return best;
    }

    /// <summary>Kann der Aufruf mit argCount Argumenten über optionale Parameter bedient werden?</summary>
    private static bool HasOptionalParameters(MethodSymbol method, int argCount)
    {
        if (argCount > method.Parameters.Count) return false;
        for (int i = argCount; i < method.Parameters.Count; i++)
        {
            if (method.Parameters[i].DefaultValue == null) return false;
        }
        return true;
    }

    private static bool ContainsBaseReceiver(ExpressionSyntax receiver)
    {
        return receiver switch
        {
            BaseExpressionSyntax => true,
            MemberAccessExpressionSyntax ma => ContainsBaseReceiver(ma.Receiver),
            _ => false,
        };
    }

    /// <summary>
    /// Bindet einen Member-Zugriff. allowMethod=false wird für Zuweisungsziele
    /// benutzt (dort sind Methoden kein gültiges Ziel).
    /// </summary>
    private TypeSymbol BindMemberAccess(MemberAccessExpressionSyntax node, BindingContext ctx, bool allowMethod = true)
    {
        // Punktierte Typnamen zuerst versuchen (z. B. "System.Console", "System.Collections.ArrayList").
        var dottedType = TryResolveDottedTypePath(node, ctx);
        if (dottedType != null) return dottedType;

        var receiver = node.Receiver;

        // 1) Statischer Zugriff über einen Typnamen (auch punktiert: System.Console).
        TypeSymbol? receiverType = null;
        if (receiver is IdentifierExpressionSyntax identifier)
        {
            receiverType = ResolveTypeForStaticAccess(identifier, ctx);
        }
        else if (receiver is MemberAccessExpressionSyntax nested && nested.BoundSymbol is TypeSymbol nestedType)
        {
            receiverType = nestedType;
        }
        else if (receiver is MemberAccessExpressionSyntax nestedUnbound)
        {
            // Erst den inneren Zugriff binden; wenn er zu einem Typ auflöst, statisch weiter.
            BindMemberAccess(nestedUnbound, ctx, allowMethod: true);
            if (nestedUnbound.BoundSymbol is TypeSymbol t) receiverType = t;
        }

        if (receiverType != null)
        {
            return BindStaticMember(node, receiverType, ctx, allowMethod);
        }

        // 2) Instanz-Zugriff: Empfänger auswerten.
        var valueType = BindExpression(receiver, ctx);
        node.Receiver.BoundType = valueType;

        // Typparameter-Empfänger (generische Methode): Es sind nur Member
        // von System.Object erlaubt (ToString, Equals, GetType) – die VM
        // löst sie zur Laufzeit dynamisch auf (virtueller Dispatch).
        if (valueType.IsTypeParameter)
        {
            if (!allowMethod)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2156",
                    $"Auf Werten des Typparameters '{valueType.FullName}' sind nur Methodenaufrufe möglich (v1: ToString, Equals, GetType).",
                    node.Span);
                return _binder.ObjectType;
            }
            var objectType = _binder.ResolveWrittenName("System.Object", "", new List<string>());
            if (objectType != null)
            {
                var objectMember = objectType.GetMethodCandidates(node.MemberName)
                    .FirstOrDefault(m => !m.IsStatic && CheckAccess(m, ctx, node.Span));
                if (objectMember != null)
                {
                    node.BoundSymbol = objectMember;
                    node.BoundType = objectMember.ReturnType;
                    return objectMember.ReturnType;
                }
            }
            _diag.Add(DiagnosticSeverity.Error, "HX2156",
                $"Auf Werten des Typparameters '{valueType.FullName}' sind nur System.Object-Member möglich (v1: ToString, Equals, GetType) – nicht '{node.MemberName}'.",
                node.Span);
            return _binder.ObjectType;
        }

        if (valueType.IsArray)
        {
            if (node.MemberName == "Length")
            {
                node.BoundSymbol = new BuiltinMemberSymbol("Length", BuiltinMemberKind.ArrayLength,
                    "System.Array::get_Length", Array.Empty<TypeSymbol>(), _binder.IntType);
                return _binder.IntType;
            }
            _diag.Add(DiagnosticSeverity.Error, "HX2098",
                $"Arrays haben nur die Property 'Length', nicht '{node.MemberName}'.", node.Span);
            return _binder.ObjectType;
        }

        // Primitive bekommen ihre Member über eine Brückenklasse aus der BCL
        // (int -> System.Int32, string -> System.String, object -> System.Object).
        var wertTypVorBrücke = valueType;
        if (valueType.IsPrimitive && valueType.Primitive != HelixPrimitiveKind.Void)
        {
            var bridge = ResolveBridgeClass(valueType);
            if (bridge is null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2099",
                    $"Für den Primitiv '{valueType.FullName}' wurde keine Brückenklasse gefunden (BCL fehlt?).", node.Span);
                return _binder.ObjectType;
            }
            valueType = bridge;
        }

        if (!valueType.IsClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2099",
                $"Der Typ '{valueType.FullName}' hat keine Member.", node.Span);
            return _binder.ObjectType;
        }

        // Feld?
        var field = valueType.FindField(node.MemberName);
        if (field != null && !field.IsStatic && CheckAccess(field, ctx, node.Span))
        {
            node.BoundSymbol = field;
            return field.Type;
        }

        // Property?
        var prop = valueType.FindProperty(node.MemberName);
        if (prop != null && !prop.IsIndexer && CheckAccess(prop, ctx, node.Span))
        {
            if (prop.Getter == null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2100",
                    $"Die Property '{prop.Name}' hat keinen getter.", node.Span);
                return _binder.ObjectType;
            }
            node.BoundSymbol = prop;
            return prop.Type;
        }

        // Methode? (nur sinnvoll, wenn anschließend aufgerufen wird)
        if (allowMethod)
        {
            var method = FindCallable(valueType, node.MemberName, ctx, node.Span, staticOnly: false);
            if (method != null)
            {
                node.BoundSymbol = method;
                return method.ReturnType;
            }

            // Delegat-Empfänger ohne eigenen Member: "obj.callback(x)" ruft
            // den Delegaten auf (über die .invoke-Signatur des Typs). Member
            // aus System.Delegate (GetName, ToString, …) wurden oben bereits
            // über die Basisklasse gefunden.
            if (valueType.IsDelegateType)
            {
                var invoke = FindInvokeSignature(valueType);
                if (invoke != null)
                {
                    node.BoundSymbol = invoke;
                    node.BoundType = invoke.ReturnType;
                    return invoke.ReturnType;
                }
            }
        }

        // Erweiterungsmethoden: zuletzt — Instanz-Member des Empfängers
        // gewinnen immer. Sichtbar über using/Namespace der extension-Klasse.
        // Bei Primitiven zusätzlich den Primitive-Typ versuchen (die
        // Brückenklasse "System.String" und der Primitive "string" sind
        // dieselbe Sichtbarkeit).
        var (extNs, extUsings) = _binder.GetFileScopeForContext(ctx);
        var extension = _binder.FindExtensionMethod(valueType, node.MemberName, extNs, extUsings, out var extensionMap)
            ?? _binder.FindExtensionMethod(wertTypVorBrücke, node.MemberName, extNs, extUsings, out extensionMap);
        if (extension != null)
        {
            node.BoundSymbol = extension;
            node.BoundViaExtension = true;
            node.BoundExtensionMap = extensionMap;
            return extension.ReturnType;
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2101",
            $"'{valueType.FullName}' enthält keinen Member '{node.MemberName}'.", node.Span);
        return _binder.ObjectType;
    }

    /// <summary>Löst einen Bezeichner als Typnamen auf (für statische Zugriffe wie "Console.WriteLine").</summary>
    private TypeSymbol? ResolveTypeForStaticAccess(IdentifierExpressionSyntax identifier, BindingContext ctx)
    {
        if (ctx.Locals.ContainsKey(identifier.Name)) return null;
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        return _binder.ResolveWrittenName(identifier.Name, ns, usings);
    }

    /// <summary>
    /// Versucht, eine Member-Zugriffskette als punktierten Typnamen zu lesen
    /// ("System.Console", "System.Collections.ArrayList"). Gibt null zurück,
    /// wenn es sich um einen normalen Wert-Zugriff handelt.
    /// </summary>
    private TypeSymbol? TryResolveDottedTypePath(MemberAccessExpressionSyntax node, BindingContext ctx)
    {
        if (node.Receiver is IdentifierExpressionSyntax ident)
        {
            // Lokale Variablen und Parameter haben Vorrang – dann ist es kein Typ-Pfad.
            if (ctx.Locals.ContainsKey(ident.Name)) return null;

            var (ns, usings) = _binder.GetFileScopeForContext(ctx);
            var leftAsType = _binder.ResolveWrittenName(ident.Name, ns, usings);
            if (leftAsType != null) return null; // linkes Glied ist bereits ein Typ -> normaler statischer Zugriff

            var candidate = _binder.TryResolveTypeName(ident.Name + "." + node.MemberName);
            if (candidate != null)
            {
                node.BoundSymbol = candidate;
                return candidate;
            }
            return null;
        }
        if (node.Receiver is MemberAccessExpressionSyntax ma)
        {
            var leftType = TryResolveDottedTypePath(ma, ctx);
            if (leftType != null)
            {
                var candidate = _binder.TryResolveTypeName(leftType.FullName + "." + node.MemberName);
                if (candidate != null)
                {
                    node.BoundSymbol = candidate;
                    return candidate;
                }
                return null; // linker Teil ist ein Typ, das Member aber nicht -> statischer Zugriff
            }
        }
        return null;
    }

    private TypeSymbol BindStaticMember(MemberAccessExpressionSyntax node, TypeSymbol type, BindingContext ctx, bool allowMethod)
    {
        // Primitive bekommen ihre statischen Member über eine Brückenklasse
        // (int.Parse -> System.Int32::Parse, String.IsNullOrEmpty -> System.String).
        if (type.IsPrimitive && type.Primitive != HelixPrimitiveKind.Void)
        {
            var bridge = ResolveBridgeClass(type);
            if (bridge is null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2103",
                    $"Für den Primitiv '{type.FullName}' wurde keine Brückenklasse gefunden (BCL fehlt?).", node.Span);
                return _binder.ObjectType;
            }
            type = bridge;
        }

        node.BoundSymbol = type; // vorläufig: Typ-Kontext

        // Statisches Feld?
        var field = type.FindField(node.MemberName);
        if (field != null && field.IsStatic && CheckAccess(field, ctx, node.Span))
        {
            node.BoundSymbol = field;
            return field.Type;
        }

        // Statische Property?
        var prop = type.FindProperty(node.MemberName);
        if (prop != null && prop.Flags.HasFlag(MemberFlags.Static) && !prop.IsIndexer && CheckAccess(prop, ctx, node.Span))
        {
            if (prop.Getter == null)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2102",
                    $"Die Property '{prop.Name}' hat keinen getter.", node.Span);
                return _binder.ObjectType;
            }
            node.BoundSymbol = prop;
            return prop.Type;
        }

        // Statische Methode (wird vom Invocation-Binder verwendet).
        if (allowMethod)
        {
            var method = type.GetMethodCandidates(node.MemberName).FirstOrDefault(m => m.IsStatic);
            if (method != null && CheckAccess(method, ctx, node.Span))
            {
                node.BoundSymbol = method;
                return method.ReturnType;
            }
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2103",
            $"'{type.FullName}' enthält keinen statischen Member '{node.MemberName}'.", node.Span);
        return _binder.ObjectType;
    }

    /// <summary>
    /// Für die Member-Suche: Primitive werden auf ihre Brückenklasse
    /// abgebildet (int -> System.Int32 usw.), alle anderen Typen bleiben.
    /// </summary>
    private TypeSymbol? ResolveLookupType(TypeSymbol type)
    {
        if (!type.IsPrimitive || type.Primitive == HelixPrimitiveKind.Void) return type;
        return ResolveBridgeClass(type);
    }

    /// <summary>
    /// Brückenklasse für einen Primitiv: Klassen aus der BCL, die die Member
    /// der Primitives bereitstellen (int -> System.Int32, string -> System.String,
    /// bool -> System.Boolean, object -> System.Object).
    /// </summary>
    private TypeSymbol? ResolveBridgeClass(TypeSymbol primitive)
    {
        string? className = primitive.Primitive switch
        {
            HelixPrimitiveKind.Int => "System.Int32",
            HelixPrimitiveKind.Long => "System.Int64",
            HelixPrimitiveKind.Byte => "System.Byte",
            HelixPrimitiveKind.Double => "System.Double",
            HelixPrimitiveKind.Char => "System.Char",
            HelixPrimitiveKind.String => "System.String",
            HelixPrimitiveKind.Bool => "System.Boolean",
            HelixPrimitiveKind.Object => "System.Object",
            _ => null,
        };
        if (className is null) return null;
        var bridge = _binder.TryResolveTypeName(className, primitiveAlias: false);
        return bridge != null && bridge.IsClass ? bridge : null;
    }

    /// <summary>Findet eine aufrufbare Methode (für Fehlermeldungen und Basisketten).</summary>
    private MethodSymbol? FindCallable(TypeSymbol type, string name, BindingContext ctx, SourceSpan span, bool staticOnly)
    {
        foreach (var candidate in type.GetMethodCandidates(name))
        {
            if (staticOnly && !candidate.IsStatic) continue;
            if (!staticOnly && candidate.IsStatic) continue;
            if (CheckAccess(candidate, ctx, span)) return candidate;
        }
        return null;
    }

    // ------------------------------------------------------------------
    // Elementzugriff, new, cast, is
    // ------------------------------------------------------------------

    private TypeSymbol BindElementAccess(ElementAccessExpressionSyntax node, BindingContext ctx)
    {
        var receiverType = BindExpression(node.Receiver, ctx);
        var indexType = BindExpression(node.Index, ctx);

        // Primitive Empfänger (z. B. string) über ihre Brückenklasse behandeln,
        // damit "text[index]" den externen Indexer von System.String findet.
        if (receiverType.IsPrimitive && receiverType.Primitive != HelixPrimitiveKind.Void)
        {
            var bridge = ResolveBridgeClass(receiverType);
            if (bridge != null) receiverType = bridge;
        }

        if (receiverType.IsArray)
        {
            if (indexType.Primitive != HelixPrimitiveKind.Int)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2105",
                    $"Der Array-Index muss vom Typ 'int' sein (ist '{indexType.FullName}').", node.Index.Span);
            }
            return receiverType.ElementType!;
        }

        if (receiverType.IsClass)
        {
            var indexer = receiverType.FindProperty("Item");
            if (indexer != null && indexer.IsIndexer && CheckAccess(indexer, ctx, node.Span))
            {
                if (indexer.Getter == null)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2106",
                        "Der Indexer hat keinen getter.", node.Span);
                    return _binder.ObjectType;
                }
                var indexParam = indexer.Getter.Parameters.FirstOrDefault();
                if (indexParam != null && ConversionCost(indexType, indexParam.Type) < 0)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2107",
                        $"Der Index hat nicht den Typ '{indexParam.Type.FullName}'.", node.Index.Span);
                }
                node.BoundSymbol = indexer;
                return indexer.Type;
            }
        }

        _diag.Add(DiagnosticSeverity.Error, "HX2108",
            $"Auf '{receiverType.FullName}' kann nicht per Index zugegriffen werden.", node.Span);
        return _binder.ObjectType;
    }

    /// <summary>
    /// Lambdas binden erst mit ihrem Delegat-Zieltyp (dort stehen die
    /// Parametertypen). Bis dahin gilt der Ausdruck als object-Platzhalter;
    /// die Konvertierung passiert in den Delegat-Parametern der Aufrufe
    /// oder in RequireConvertible (Zuweisung, Lokale, Rückgabe).
    /// </summary>
    /// <summary>
    /// Bindet ein out/ref-Argument: Die Ziel-Variable (bestehend oder inline
    /// deklariert) plus eine temporäre OutRef&lt;T&gt;-Box, die als Argument
    /// übergeben wird. Nach dem Aufruf kopiert der Emitter den Box-Wert in
    /// die Ziel-Variable.
    /// </summary>
    private TypeSymbol BindOutArgument(OutArgumentSyntax outArg, BindingContext ctx)
    {
        LocalSymbol targetLocal;
        TypeSymbol targetType;
        if (outArg.Name != null)
        {
            // Inline-Deklaration: "out int x".
            var declaredType = ResolveTypeInContext(outArg.Type!, ctx, outArg.Span);
            if (declaredType is null) return _binder.ObjectType;
            if (ctx.Locals.ContainsKey(outArg.Name))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2059",
                    $"Die lokale Variable '{outArg.Name}' existiert bereits.", outArg.Span);
                return _binder.ObjectType;
            }
            var targetSlot = ctx.NextSlot++;
            targetLocal = new LocalSymbol(outArg.Name, declaredType, targetSlot);
            ctx.DeclareLocal(targetLocal);
            targetType = declaredType;
        }
        else
        {
            // Bestehende Variable: "out x".
            var expressionType = BindExpression(outArg.Value!, ctx);
            if (outArg.Value is IdentifierExpressionSyntax ident && ident.BoundSymbol is LocalSymbol bestehend)
            {
                targetLocal = bestehend;
                targetType = bestehend.Type;
            }
            else
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2195",
                    "out/ref-Argumente brauchen eine lokale Variable als Ziel.", outArg.Span);
                return _binder.ObjectType;
            }
        }

        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var boxTyp = _binder.ResolveWrittenName("System.OutRef<" + targetType.FullName + ">", ns, usings);
        if (boxTyp is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2194",
                "out/ref-Argumente brauchen die BCL-Klasse 'System.OutRef<T>' (BCL neu bauen).", outArg.Span);
            return _binder.ObjectType;
        }
        var boxSlot = ctx.NextSlot++;
        var boxLocal = new LocalSymbol("__out_" + targetLocal.Name, boxTyp, boxSlot);
        ctx.DeclareLocal(boxLocal);
        outArg.BoundTempSymbol = boxLocal;
        outArg.BoundTargetSymbol = targetLocal;
        outArg.BoundValueField = boxTyp.Fields.FirstOrDefault(f => f.Name == "value");
        return boxTyp;
    }

    private TypeSymbol BindLambdaPlaceholder(LambdaExpressionSyntax lambda, BindingContext ctx)
    {
        // Bereits an einen Delegaten gebunden (Erneut-Bindung in verketteten
        // Erweiterungsaufrufen): den gebundenen Delegattyp liefern.
        if (lambda.BoundAsDelegate && lambda.BoundType != null) return lambda.BoundType;
        lambda.BoundType = _binder.ObjectType;
        return _binder.ObjectType;
    }

    /// <summary>
    /// true, wenn der Typ ein Expression&lt;T&gt; ist (Basis
    /// "System.Linq.Expressions.Expression" mit Typparameter).
    /// </summary>
    private static bool IsExpressionTreeType(TypeSymbol typ)
    {
        return typ.IsGenericInstance && GenericBase(typ) == "System.Linq.Expressions.Expression";
    }

    /// <summary>
    /// Bindet ein Lambda als Ausdrucksbaum: Der innere Delegattyp
    /// ("Expression&lt;Func&lt;int, bool&gt;&gt;" -> Func&lt;int, bool&gt;) gibt die
    /// Parametertypen vor, der Körper wird typgeprüft gebunden — der Emitter
    /// baut dann BCL-Knoten-Objekte statt Bytecode.
    /// </summary>
    private void BindLambdaAsExpressionTree(LambdaExpressionSyntax lambda, TypeSymbol expressionTyp, BindingContext ctx)
    {
        var delegateType = expressionTyp.GenericArguments[0];
        if (!delegateType.IsDelegateType)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2186",
                $"Der Typparameter von '{expressionTyp.FullName}' muss ein Delegattyp sein (Func<…>/Action<…>), nicht '{delegateType.FullName}'.",
                lambda.Span);
            return;
        }
        if (lambda.BlockBody != null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2187",
                "Blockkörper werden in Expression-Bäumen nicht unterstützt — nutze einen Ausdruckskörper ('x => x > 5').",
                lambda.Span);
            return;
        }
        BindLambdaAsDelegate(lambda, delegateType, ctx);
        lambda.BoundAsExpressionTree = true;
        lambda.BoundExpressionTreeTarget = expressionTyp;
    }

    /// <summary>
    /// Bindet ein Lambda an einen Delegatentyp: Parameter(typen) kommen aus
    /// der .invoke-Signatur, der Körper wird in eine versteckte statische
    /// Methode ("&lt;Lambda&gt;N") übersetzt, der Knoten als
    /// Delegatkonvertierung markiert (Emitter: NewDelegate).
    /// </summary>
    private void BindLambdaAsDelegate(LambdaExpressionSyntax lambda, TypeSymbol delegateType, BindingContext outerContext)
    {
        if (lambda.BoundAsDelegate) return;
        var invoke = FindInvokeSignature(delegateType);
        if (invoke == null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2164",
                $"Der Typ '{delegateType.FullName}' ist kein Delegat — ein Lambda braucht einen Delegat-Zieltyp.", lambda.Span);
            return;
        }
        if (lambda.Parameters.Count != invoke.Parameters.Count)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2165",
                $"Das Lambda hat {lambda.Parameters.Count} Parameter, der Delegat '{delegateType.FullName}' erwartet {invoke.Parameters.Count}.",
                lambda.Span);
            return;
        }

        // Parametertypen: vom Delegat übernehmen (typinferiert) oder gegen
        // die geschriebenen Typen prüfen.
        var parameter = new List<ParameterSymbol>();
        var (ns, usings) = _binder.GetFileScopeForContext(outerContext);
        for (int i = 0; i < lambda.Parameters.Count; i++)
        {
            var targetType = invoke.Parameters[i].Type;
            var gesch = lambda.Parameters[i];
            if (gesch.TypeName != null)
            {
                var geschrieben = _binder.ResolveWrittenName(gesch.TypeName, ns, usings);
                if (geschrieben is null)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2041",
                        $"Der Typ '{gesch.TypeName}' wurde nicht gefunden.", gesch.Span);
                    return;
                }
                if (geschrieben.FullName != targetType.FullName)
                {
                    _diag.Add(DiagnosticSeverity.Error, "HX2166",
                        $"Der Lambda-Parameter '{gesch.Name}' hat den Typ '{geschrieben.FullName}', der Delegat erwartet '{targetType.FullName}'.",
                        gesch.Span);
                    return;
                }
            }
            parameter.Add(new ParameterSymbol(gesch.Name, targetType));
        }

        // Versteckte Methode: IMMER Instanz-Methode auf der Display-Klasse
        // der Methode (__Closure_N). Nicht-erfassende Lambdas bekommen eine
        // leere Display-Instanz — korrekt und einheitlich; die Optimierung
        // (statisch ohne Capture) bleibt späterem Feinschliff vorbehalten.
        var block = new BlockSyntax { Span = lambda.Span };
        _lambdaCounter++;

        // this der Umgebung erfassen, falls vorhanden (wie in .NET):
        // implizite this-Zugriffe im Lambda laufen über das Display-Feld.
        FieldSymbol? closureThisField = null;
        TypeSymbol display;
        if (outerContext.ClosureType != null)
        {
            // Verschachteltes Lambda: gleiche Display-Klasse wie die Umgebung.
            display = outerContext.ClosureType;
            closureThisField = outerContext.ClosureThisField;
        }
        else if (outerContext.HasThis)
        {
            display = _binder.EnsureClosure(outerContext.CurrentMethod);
            closureThisField = _binder.CaptureThis(outerContext.CurrentMethod, outerContext.CurrentType);
        }
        else
        {
            display = _binder.EnsureClosure(outerContext.CurrentMethod);
        }

        var method = new MethodSymbol("<Lambda>" + _lambdaCounter, invoke.ReturnType,
            MemberFlags.Public, display, block);
        method.ClosureThisField = closureThisField;

        // Capture-Vorrat: alle Variablen der Umgebung als erfassbare
        // Referenzen vorbereiten. Was der Körper TATSÄCHLICH benutzt,
        // wird nach dem Binden in die Display-Klasse gehoben (Used-Marker
        // setzt BindIdentifier).
        var ctx = new BindingContext
        {
            CurrentType = outerContext.CurrentType,   // Member-Auflösung bleibt im umgebenden Typ
            CurrentMethod = method,
            ClosureThisField = closureThisField,
            ClosureType = display,
            InLambdaBody = true,
        };
        for (int i = 0; i < parameter.Count; i++)
        {
            parameter[i].Slot = i + 1; // Instanz-Methode: this = Slot 0
            method.Parameters.Add(parameter[i]);
            ctx.DeclareLocal(new LocalSymbol(parameter[i].Name, parameter[i].Type, parameter[i].Slot) { IsParameter = true });
        }

        var captures = new List<LocalSymbol>(); // Lambda-seitige Referenzen
        foreach (var outerLocal in outerContext.Locals.Values)
        {
            if (ctx.Locals.ContainsKey(outerLocal.Name)) continue; // Parameter schattiert
            var capture = new LocalSymbol(outerLocal.Name, outerLocal.Type, -1)
            {
                CapturedRef = true,
                CapturedOriginal = outerLocal,
            };
            captures.Add(capture);
            ctx.DeclareLocal(capture);
        }

        ctx.NextSlot = parameter.Count + 1;

        int diagBefore = _diag.Items.Count;

        if (lambda.BlockBody != null)
        {
            foreach (var stmt in lambda.BlockBody.Statements)
            {
                BindStatement(stmt, ctx);
                block.Statements.Add(stmt);
            }
            // "Nicht alle Pfade geben einen Wert zurück" wie bei Methoden.
            if (invoke.ReturnType.Primitive != HelixPrimitiveKind.Void && !HelixBinder.AlwaysExits(lambda.BlockBody))
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2128",
                    "Nicht alle Pfade des Lambda-Körpers geben einen Wert zurück.", lambda.Span);
            }
        }
        else
        {
            var valueType = BindExpression(lambda.ExpressionBody!, ctx);
            if (invoke.ReturnType.Primitive == HelixPrimitiveKind.Void)
            {
                // Ausdruck als Anweisung ausführen (bei Wert-Ausdrücken
                // verwirft der Emitter den Stapelwert), dann plain return.
                block.Statements.Add(new ExpressionStatementSyntax(lambda.ExpressionBody!, lambda.Span));
                block.Statements.Add(new ReturnStatementSyntax(null, lambda.Span));
            }
            else
            {
                RequireConvertible(valueType, invoke.ReturnType, lambda.ExpressionBody!, ctx,
                    "Der Lambda-Rückgabewert passt nicht zum Delegat.");
                block.Statements.Add(new ReturnStatementSyntax(lambda.ExpressionBody, lambda.Span));
            }
        }

        // Genutzte erfassbare Referenzen in die Display-Klasse heben. Die
        // Kette (Referenz -> Referenz -> ...) bis zum echten Original laufen —
        // das Feld hängt am Original, Kopien gehen an dessen Besitzer-Methode.
        foreach (var capture in captures)
        {
            if (!capture.CapturedUsed) continue;
            var original = capture.CapturedOriginal;
            while (original != null && original.CapturedRef && original.CapturedOriginal != null)
            {
                original = original.CapturedOriginal;
            }
            capture.CapturedField = _binder.CaptureVariable(display, outerContext.CurrentMethod, original!);
        }

        method.TotalLocalSlots = ctx.NextSlot;
        display.Methods.Add(method);
        lambda.BoundAsDelegate = true;
        lambda.BoundSymbol = new DelegateConversionSymbol(method, delegateType, implicitThis: false);
        lambda.BoundType = delegateType;
    }

    private int _lambdaCounter;

    private TypeSymbol BindNewObject(NewObjectExpressionSyntax node, BindingContext ctx)
    {
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var type = _binder.ResolveWrittenName(node.TypeName, ns, usings);
        if (type is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2109",
                $"Der Typ '{node.TypeName}' wurde nicht gefunden.", node.Span);
            return _binder.ObjectType;
        }
        if (!type.IsClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2110",
                $"Von '{type.FullName}' kann keine Instanz erzeugt werden (nur Klassen).", node.Span);
            return _binder.ObjectType;
        }
        if (type.IsAbstractClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2111",
                $"Die abstrakte Klasse '{type.FullName}' kann nicht instanziiert werden.", node.Span);
        }
        if (type.IsStaticClass)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2112",
                $"Die statische Klasse '{type.FullName}' kann nicht instanziiert werden.", node.Span);
        }

        // Mocks werden nur in test-Methoden erzeugt — im Normal-Build
        // werden sie zusammen mit den Testmethoden entfernt.
        bool istTestMethod = ctx.CurrentMethod.Flags.HasFlag(MemberFlags.Test)
                             || ctx.CurrentType.Flags.HasFlag(TypeFlags.Test);
        if (type.FullName.StartsWith("__Mock_") && !istTestMethod)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2170",
                "Mocks dürfen nur in test-Methoden erzeugt werden (im Normal-Build werden sie entfernt).",
                node.Span);
        }

        var argTypes = node.Arguments.Select(a => BindExpression(a, ctx)).ToList();
        var ctors = type.Methods.Where(m => m.IsConstructor).ToList();
        var ctor = ResolveMethodOverload(ctors, argTypes, node.Span, node.TypeName);
        if (ctor == null && System.Environment.GetEnvironmentVariable("HELIX_DEBUG_CTOR") != null)
        {
            System.Console.Error.WriteLine($"[DEBUG] Typ={type.FullName} IsGenericInstance={type.IsGenericInstance} IsExternal={type.IsExternal} Methoden={type.Methods.Count} Ctor-Kandidaten={ctors.Count}");
        }
        if (ctor != null)
        {
            node.BoundSymbol = ctor;
        }
        else if (argTypes.Count == 0)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2113",
                $"'{type.FullName}' hat keinen parameterlosen Konstruktor.", node.Span);
        }
        return type;
    }

    private TypeSymbol BindArrayCreation(ArrayCreationExpressionSyntax node, BindingContext ctx)
    {
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var elementType = _binder.ResolveWrittenName(node.ElementType, ns, usings);

        // Typparameter der umgebenden generischen Klasse ("new T[8]").
        if (elementType is null && ctx.CurrentType?.IsGenericDefinition == true)
        {
            elementType = ctx.CurrentType.GenericParameters.FirstOrDefault(p => p.Name == node.ElementType);
        }
        if (elementType is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2114",
                $"Der Elementtyp '{node.ElementType}' wurde nicht gefunden.", node.Span);
            return _binder.ObjectType;
        }
        node.BoundElementType = elementType;
        if (elementType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2115", "Arrays vom Typ 'void' gibt es nicht.", node.Span);
            return _binder.ObjectType;
        }

        if (node.Size != null)
        {
            var sizeType = BindExpression(node.Size, ctx);
            if (sizeType.Primitive != HelixPrimitiveKind.Int)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2116",
                    $"Die Array-Größe muss vom Typ 'int' sein.", node.Size.Span);
            }
        }
        else if (node.Initializer != null)
        {
            foreach (var element in node.Initializer)
            {
                var elemType = BindExpression(element, ctx);
                RequireConvertible(elemType, elementType, element, ctx,
                    $"Der Wert passt nicht in das Array vom Typ '{elementType.FullName}'.");
            }
        }

        return TypeSymbol.ArrayType(elementType.FullName + "[]", elementType);
    }

    private TypeSymbol BindCast(CastExpressionSyntax cast, BindingContext ctx)
    {
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var targetType = _binder.ResolveWrittenName(cast.TargetTypeName, ns, usings);
        var sourceType = BindExpression(cast.Expression, ctx);

        if (targetType is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2117",
                $"Der Typ '{cast.TargetTypeName}' wurde nicht gefunden.", cast.Span);
            return _binder.ObjectType;
        }
        if (targetType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2118", "Es kann nicht nach 'void' umgewandelt werden.", cast.Span);
            return _binder.ObjectType;
        }

        // Nutzerdefinierte Konvertierungen: op_Explicit (auch bei implizit
        // möglichen Umwandlungen zulässig, wie in C#), sonst op_Implicit.
        // Sie haben Vorrang vor den eingebauten Formen — der Cast läuft dann
        // über den statischen Operator-Aufruf.
        if (sourceType.IsClass || targetType.IsClass)
        {
            cast.BoundConversion = FindeConversion(sourceType, targetType, "op_Explicit")
                ?? FindeConversion(sourceType, targetType, "op_Implicit");
        }
        if (cast.BoundConversion != null)
        {
            cast.BoundTargetType = targetType;
            return targetType;
        }

        int cost = ConversionCost(sourceType, targetType);
        bool enumConversion = (sourceType.IsEnum && targetType.Primitive == HelixPrimitiveKind.Int)
                           || (sourceType.Primitive == HelixPrimitiveKind.Int && targetType.IsEnum);
        if (enumConversion)
        {
            // int <-> enum: immer explizit (wie in C#).
        }
        else if (cost < 0 && ConversionCost(targetType, sourceType) >= 0)
        {
            // Umkehrrichtung: explizite Umwandlung (z. B. object -> string).
        }
        else if (cost < 0)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2119",
                $"Eine Umwandlung von '{sourceType.FullName}' nach '{targetType.FullName}' ist nicht möglich.", cast.Span);
        }
        cast.BoundTargetType = targetType;
        return targetType;
    }

    private TypeSymbol BindIs(IsExpressionSyntax isExpr, BindingContext ctx)
    {
        var (ns, usings) = _binder.GetFileScopeForContext(ctx);
        var targetType = _binder.ResolveWrittenName(isExpr.TypeName, ns, usings);
        BindExpression(isExpr.Expression, ctx);

        if (targetType is null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2120",
                $"Der Typ '{isExpr.TypeName}' wurde nicht gefunden.", isExpr.Span);
        }
        else if (targetType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2121", "'is void' ist nicht sinnvoll.", isExpr.Span);
        }
        isExpr.BoundTargetType = targetType;
        return _binder.BoolType;
    }

    // ==================================================================
    // Typ- und Konvertierungshilfen
    // ==================================================================

    private void RequireIntBinary(TypeSymbol left, TypeSymbol right, string op, SourceSpan span)
    {
        if (left.Primitive != HelixPrimitiveKind.Int || right.Primitive != HelixPrimitiveKind.Int)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2122",
                $"Der Operator '{op}' braucht zwei int-Werte (ist '{left.FullName}' und '{right.FullName}').", span);
        }
    }

    private void RequireIntType(TypeSymbol type, string op, SourceSpan span)
    {
        if (type.Primitive is not (HelixPrimitiveKind.Int or HelixPrimitiveKind.Long or HelixPrimitiveKind.Byte))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2123",
                $"Der Operator '{op}' braucht einen int-Wert (ist '{type.FullName}').", span);
        }
    }

    /// <summary>Zahlen-Familie für Meldungen.</summary>
    private static string NumericName(TypeSymbol type) => type.FullName;

    private void RequireBoolType(TypeSymbol type, string op, SourceSpan span)
    {
        if (type.Primitive != HelixPrimitiveKind.Bool)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2124",
                $"Der Operator '{op}' braucht bool-Werte (ist '{type.FullName}').", span);
        }
    }

    private static string OpName(BinaryOperatorKind op) => op switch
    {
        BinaryOperatorKind.Add => "+",
        BinaryOperatorKind.Sub => "-",
        BinaryOperatorKind.Mul => "*",
        BinaryOperatorKind.Div => "/",
        BinaryOperatorKind.Mod => "%",
        BinaryOperatorKind.Shl => "<<",
        BinaryOperatorKind.Shr => ">>",
        BinaryOperatorKind.BitAnd => "&",
        BinaryOperatorKind.BitOr => "|",
        BinaryOperatorKind.BitXor => "^",
        BinaryOperatorKind.Eq => "==",
        BinaryOperatorKind.Ne => "!=",
        BinaryOperatorKind.Lt => "<",
        BinaryOperatorKind.Gt => ">",
        BinaryOperatorKind.Le => "<=",
        BinaryOperatorKind.Ge => ">=",
        _ => "+",
    };

    private static string OpToken(AssignmentOperatorKind op) => op switch
    {
        AssignmentOperatorKind.Assign => "=",
        AssignmentOperatorKind.PlusAssign => "+=",
        AssignmentOperatorKind.MinusAssign => "-=",
        AssignmentOperatorKind.StarAssign => "*=",
        AssignmentOperatorKind.SlashAssign => "/=",
        AssignmentOperatorKind.PercentAssign => "%=",
        _ => "=",
    };

    /// <summary>
    /// Konvertierungskosten: 0 = exakt, 1 = implizit möglich, -1 = nicht möglich.
    /// </summary>
    /// <summary>
    /// Sucht eine nutzerdefinierte Konvertierung: op_Implicit/op_Explicit
    /// auf dem Quell- oder Ziel-Typ (Parameter: die Quelle, Rückgabe: das Ziel).
    /// </summary>
    private MethodSymbol? FindeConversion(TypeSymbol from, TypeSymbol to, string opName)
    {
        foreach (var owner in new[] { from, to })
        {
            if (!owner.IsClass) continue;
            foreach (var m in owner.GetMethodCandidates(opName))
            {
                if (m.ParamTypeRefs.Count == 1
                    && m.ParamTypeRefs[0] == from.FullName
                    && m.ReturnType.FullName == to.FullName)
                {
                    return m;
                }
            }
        }
        return null;
    }

    private int ConversionCost(TypeSymbol from, TypeSymbol to)
    {
        if (from.FullName == to.FullName) return 0;
        // Lambda -> Expression<T>-Baum: Der Baum entsteht direkt aus dem
        // Lambda — das Lambda trägt den inneren Delegattyp als BoundType.
        if (IsExpressionTreeType(to) && from.IsDelegateType)
        {
            return from.FullName == to.GenericArguments[0].FullName ? 0 : -1;
        }
        // Typparameter (generische Methoden): die VM ist dynamisch getypt,
        // daher passt ein Wert vom Typ T zu jedem Zieltyp (Kosten 1).
        if (from.IsTypeParameter || to.IsTypeParameter) return 1;
        if (to.IsInterface && from.IsClass)
        {
            _ = from.DerivesFrom(to);
        }
        if (to.Primitive == HelixPrimitiveKind.Object && from.Primitive != HelixPrimitiveKind.Void) return 1;

        // Numerische Erweiterungen (wie in C#):
        //   char -> int -> double, jeweils implizit.
        if (to.Primitive == HelixPrimitiveKind.Int && from.Primitive == HelixPrimitiveKind.Char) return 1;
        if (to.Primitive == HelixPrimitiveKind.Int && from.Primitive == HelixPrimitiveKind.Byte) return 1;
        if (to.Primitive == HelixPrimitiveKind.Byte &&
            from.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Char) return 1;
        if (to.Primitive == HelixPrimitiveKind.Long &&
            from.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Char or HelixPrimitiveKind.Byte) return 1;
        if (to.Primitive == HelixPrimitiveKind.Double &&
            from.Primitive is HelixPrimitiveKind.Int or HelixPrimitiveKind.Long
                or HelixPrimitiveKind.Char or HelixPrimitiveKind.Byte) return 1;

        if (from.IsClass && to.IsClass && from.DerivesFrom(to)) return 1;
        if (from.IsArray && to.Primitive == HelixPrimitiveKind.Object) return 1;

        // Nutzerdefinierte implizite Konvertierungen (op_Implicit) — Kosten 2
        // (nach allen eingebauten Formen, also bevorzugt diese).
        if (FindeConversion(from, to, "op_Implicit") != null) return 2;
        return -1;
    }

    private bool IsConvertible(TypeSymbol from, TypeSymbol to) => ConversionCost(from, to) >= 0;

    /// <summary>Prüft eine implizite Umwandlung (mit Null-Literal-Sonderfall).</summary>
    private void RequireConvertible(TypeSymbol from, TypeSymbol to, ExpressionSyntax expr, BindingContext ctx, string message)
    {
        if (from.FullName == to.FullName) return;
        if (ConversionCost(from, to) >= 0)
        {
            // Nutzerdefinierte implizite Konvertierung: der Emitter fügt den
            // op_Implicit-Aufruf an (Kosten 2 = nutzerdefiniert).
            if (ConversionCost(from, to) == 2)
            {
                expr.BoundConversion = FindeConversion(from, to, "op_Implicit");
            }
            return;
        }

        // Methodengruppe -> Delegat: "Vergleich v = Werkzeuge.Max;".
        // Die Signatur der Methode muss zum Delegatentyp passen.
        if (to.IsDelegateType && expr.BoundSymbol is MethodSymbol group)
        {
            ConvertMethodGroup(expr, group, to);
            return;
        }

        // Lambda -> Expression<T>-Baum: kein Bytecode, sondern Knoten-Objekte.
        if (IsExpressionTreeType(to) && expr is LambdaExpressionSyntax treeLambda)
        {
            BindLambdaAsExpressionTree(treeLambda, to, ctx);
            return;
        }

        // Lambda -> Delegat: "Action a = () => ...;" — Parametertypen
        // kommen vom Delegat-Zieltyp.
        if (to.IsDelegateType && expr is LambdaExpressionSyntax lambda)
        {
            BindLambdaAsDelegate(lambda, to, ctx);
            return;
        }

        // null darf nur Referenz-Typen zugewiesen werden — Wertetypen
        // (int, double, char, bool, enum) können nicht null sein.
        if (IsNullLiteral(expr) && !to.IsValueType) return;

        _diag.Add(DiagnosticSeverity.Error, "HX2125", message, expr.Span);
    }

    /// <summary>
    /// Prüft, ob die Methodensignatur zum Delegatentyp passt, und markiert
    /// den Ausdruck als Delegatkonvertierung (der Emitter erzeugt dann
    /// NewDelegate). Regeln wie in C#: Parameter kontravariant, Rückgabe
    /// kovariant.
    /// </summary>
    private void ConvertMethodGroup(ExpressionSyntax expr, MethodSymbol group, TypeSymbol delegateType)
    {
        var invoke = FindInvokeSignature(delegateType);
        if (invoke == null)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2157",
                $"Der Typ '{delegateType.FullName}' ist kein Delegat.", expr.Span);
            return;
        }

        if (group.Parameters.Count != invoke.Parameters.Count)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2157",
                $"Die Methode '{group.Name}' hat {group.Parameters.Count} Parameter, der Delegat '{delegateType.FullName}' erwartet {invoke.Parameters.Count}.",
                expr.Span);
            return;
        }

        // Parameter: der Delegat übergibt Werte an die Methode -> die
        // Delegat-Parametertypen müssen an die Methodenparameter passen.
        for (int i = 0; i < invoke.Parameters.Count; i++)
        {
            if (ConversionCost(invoke.Parameters[i].Type, group.Parameters[i].Type) < 0)
            {
                _diag.Add(DiagnosticSeverity.Error, "HX2157",
                    $"Parameter {i + 1}: '{invoke.Parameters[i].Type.FullName}' passt nicht zu '{group.Parameters[i].Type.FullName}' (Delegat '{delegateType.FullName}').",
                    expr.Span);
                return;
            }
        }

        // Rückgabe: die Methode liefert an den Delegat -> muss passend sein.
        if (invoke.ReturnType.Primitive != HelixPrimitiveKind.Void
            && group.ReturnType.Primitive == HelixPrimitiveKind.Void)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2157",
                $"Die Methode '{group.Name}' liefert kein Ergebnis, der Delegat '{delegateType.FullName}' erwartet '{invoke.ReturnType.FullName}'.",
                expr.Span);
            return;
        }
        if (invoke.ReturnType.Primitive != HelixPrimitiveKind.Void
            && ConversionCost(group.ReturnType, invoke.ReturnType) < 0)
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2157",
                $"Die Rückgabe '{group.ReturnType.FullName}' passt nicht zu '{invoke.ReturnType.FullName}' (Delegat '{delegateType.FullName}').",
                expr.Span);
            return;
        }

        bool implizitThis = expr is IdentifierExpressionSyntax && !group.IsStatic;
        expr.BoundSymbol = new DelegateConversionSymbol(group, delegateType, implizitThis);
        expr.BoundType = delegateType; // für Kostenrechnung/Überladungsprüfung
    }

    /// <summary>Liefert die .invoke-Signatur eines Delegatentyps (oder null).</summary>
    private static MethodSymbol? FindInvokeSignature(TypeSymbol typ)
        => typ.GetMethodCandidates(".invoke").FirstOrDefault();

    private static bool IsNullLiteral(ExpressionSyntax expr)
        => expr is LiteralExpressionSyntax literal && literal.Kind == LiteralKind.Null;

    private bool IsComparable(TypeSymbol left, TypeSymbol right)
    {
        // == / != : Zahlen untereinander, bool/bool, string/string,
        // Objekte untereinander (Referenz).
        // Typparameter: dynamischer Vergleich (die VM entscheidet zur Laufzeit).
        if (left.IsTypeParameter || right.IsTypeParameter) return true;
        if (IsNumeric(left) && IsNumeric(right)) return true;
        if (left.Primitive == HelixPrimitiveKind.Bool && right.Primitive == HelixPrimitiveKind.Bool) return true;
        if (left.Primitive == HelixPrimitiveKind.String && right.Primitive == HelixPrimitiveKind.String) return true;
        if (left.Primitive != HelixPrimitiveKind.Int && left.Primitive != HelixPrimitiveKind.Double &&
            left.Primitive != HelixPrimitiveKind.Bool &&
            right.Primitive != HelixPrimitiveKind.Int && right.Primitive != HelixPrimitiveKind.Double &&
            right.Primitive != HelixPrimitiveKind.Bool)
        {
            return true; // Klassen/Arrays/String-Mischformen: Laufzeitentscheidung
        }
        return false;
    }

    private bool CheckAccess(Symbol symbol, BindingContext ctx, SourceSpan span)
    {
        MemberFlags flags = symbol switch
        {
            FieldSymbol f => f.Flags,
            MethodSymbol m => m.Flags,
            PropertySymbol p => p.Flags,
            _ => MemberFlags.Public,
        };
        TypeSymbol owner = symbol switch
        {
            FieldSymbol f => f.Owner,
            MethodSymbol m => m.Owner,
            PropertySymbol p => p.Owner,
            _ => ctx.CurrentType,
        };

        if (owner.IsExternal && !flags.HasFlag(MemberFlags.Public))
        {
            _diag.Add(DiagnosticSeverity.Error, "HX2126",
                $"Der Member '{symbol.Name}' ist in der Bibliothek nicht öffentlich zugreifbar.", span);
            return false;
        }
        if (flags.HasFlag(MemberFlags.Public) || flags.HasFlag(MemberFlags.Internal)) return true;
        if (flags.HasFlag(MemberFlags.Private)) return owner == ctx.CurrentType;
        if (flags.HasFlag(MemberFlags.Protected)) return ctx.CurrentType.DerivesFrom(owner);
        return true;
    }

    private TypeSymbol ErrorType(ExpressionSyntax expr, string message)
    {
        _diag.Add(DiagnosticSeverity.Error, "HX2127", message, expr.Span);
        return _binder.ObjectType;
    }
}
