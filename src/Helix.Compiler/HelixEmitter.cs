using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Der Emitter übersetzt die annotierten AST-Knoten in Helix-Bytecode.
///
/// Grundsätze:
///  - Jeder Ausdruck legt genau einen Wert auf den Auswertungsstapel
///    (außer void-Aufrufen, die nichts hinterlassen).
///  - Sprünge arbeiten mit absoluten Offsets über Sprungmarken.
///  - Für jede Anweisung wird die Quelltext-Zeile in die Debug-Tabelle
///    geschrieben (Grundlage für Breakpoints und Schrittmodus).
///  - Der virtuelle Aufruf (CallVirt) beginnt die Methodensuche immer bei
///    der tatsächlichen Laufzeitklasse des Empfängers; base.-Aufrufe nutzen
///    Call und treffen die Basisklassen-Implementierung direkt.
/// </summary>
public sealed class HelixEmitter
{
    private readonly HelixBinder _binder;

    // Tabellen der aktuell emittierten Klasse (dedupliziert):
    private readonly Dictionary<string, int> _typeRefMap = new();
    private readonly List<string> _typeRefs = new();
    private readonly Dictionary<string, int> _stringMap = new();
    private readonly List<string> _strings = new();
    private readonly List<MethodRefEntry> _methodRefs = new();
    private readonly List<FieldRefEntry> _fieldRefs = new();

    // Schleifenkontext für break/continue:
    private readonly List<(int BreakLabel, int ContinueLabel)> _loopStack = new();

    public HelixEmitter(HelixBinder binder)
    {
        _binder = binder;
    }

    /// <summary>Emittiert eine komplette Klasse als Typdefinition.</summary>
    public TypeDefinition EmitType(TypeSymbol type)
    {
        _typeRefMap.Clear();
        _typeRefs.Clear();
        _stringMap.Clear();
        _strings.Clear();
        _methodRefs.Clear();
        _fieldRefs.Clear();
        _loopStack.Clear();

        var definition = new TypeDefinition
        {
            FullName = type.FullName,
            Flags = type.Flags,
            BaseTypeRef = type.BaseType?.FullName ?? "",
        };

        foreach (var field in type.Fields)
        {
            definition.Fields.Add(new FieldDefinition
            {
                Name = field.Name,
                TypeRef = field.Type.FullName,
                Flags = field.Flags,
                Constant = field.ConstValue,
            });
        }

        foreach (var method in type.Methods)
        {
            definition.Methods.Add(EmitMethod(method));
        }

        foreach (var prop in type.Properties)
        {
            definition.Properties.Add(new PropertyDefinition
            {
                Name = prop.Name,
                TypeRef = prop.Type.FullName,
                Flags = prop.Flags,
                GetterName = prop.Getter?.Name ?? "",
                SetterName = prop.Setter?.Name ?? "",
            });
        }

        // WICHTIG: Kopien der Tabellen zuweisen! Die Emitter-Listen werden für
        // den nächsten Typ wiederverwendet (Clear + neu befüllt) – eine
        // ReferenzZuweisung würde alle Definitionen auf dieselbe (letzte)
        // Tabelle zeigen lassen.
        definition.TypeRefs = new List<string>(_typeRefs);
        definition.Strings = new List<string>(_strings);
        definition.MethodRefs = new List<MethodRefEntry>(_methodRefs);
        definition.FieldRefs = new List<FieldRefEntry>(_fieldRefs);
        return definition;
    }

    // ==================================================================
    // Tabellen
    // ==================================================================

    private int AddTypeRef(TypeSymbol type)
    {
        if (_typeRefMap.TryGetValue(type.FullName, out int index)) return index;
        index = _typeRefs.Count;
        _typeRefs.Add(type.FullName);
        _typeRefMap[type.FullName] = index;
        return index;
    }

    private int AddString(string value)
    {
        if (_stringMap.TryGetValue(value, out int index)) return index;
        index = _strings.Count;
        _strings.Add(value);
        _stringMap[value] = index;
        return index;
    }

    private int AddMethodRef(MethodSymbol method)
    {
        _methodRefs.Add(new MethodRefEntry
        {
            TypeRefIndex = AddTypeRef(method.Owner),
            Name = method.Name,
            ParamTypeRefIndices = method.Parameters.Select(p => AddTypeRef(p.Type)).ToArray(),
        });
        return _methodRefs.Count - 1;
    }

    private int AddFieldRef(FieldSymbol field)
    {
        _fieldRefs.Add(new FieldRefEntry
        {
            TypeRefIndex = AddTypeRef(field.Owner),
            Name = field.Name,
        });
        return _fieldRefs.Count - 1;
    }

    // ==================================================================
    // Methoden
    // ==================================================================

    private MethodDefinition EmitMethod(MethodSymbol method)
    {
        var definition = new MethodDefinition
        {
            Name = method.Name,
            ReturnTypeRef = method.ReturnType.FullName,
            Flags = method.Flags,
            ParamTypeRefs = method.ParamTypeRefs,
        };

        // Abstrakte und externe Methoden haben keinen Bytecode.
        if (method.Body is null)
        {
            definition.LocalCount = method.Parameters.Count + (method.IsStatic ? 0 : 1);
            definition.MaxStack = 8;
            return definition;
        }

        var code = new CodeBuffer();
        var lines = new List<DebugLineEntry>();
        var sourceFiles = new List<string>();

        // Kontext für Hilfsfunktionen (lokale Namen, Ausnahmetabelle):
        _currentMethodNames = method.LocalNameList;
        _currentExceptions = definition.Exceptions;

        void RecordLine(SourceSpan span)
        {
            if (span.File.Length == 0 || span.Line == 0) return;
            int fileIndex = sourceFiles.IndexOf(span.File);
            if (fileIndex < 0)
            {
                fileIndex = sourceFiles.Count;
                sourceFiles.Add(span.File);
            }
            lines.Add(new DebugLineEntry { IlOffset = code.Offset, SourceFileIndex = fileIndex, Line = span.Line });
        }

        var localNames = method.LocalNameList
            .Select(e => new LocalNameEntry { Slot = e.Slot, Name = e.Name })
            .ToList();

        // ---- Prolog -----------------------------------------------------
        if (method.IsConstructor)
        {
            // 1) Basisklassen-Konstruktor aufrufen: this + Argumente.
            if (method.ResolvedBaseCtor != null)
            {
                code.Op(HelixOpCode.LdArg);
                code.U16(0); // this – das soeben erzeugte Objekt
                foreach (var arg in method.BaseArguments ?? new List<ExpressionSyntax>())
                {
                    EmitExpression(arg, code, RecordLine);
                }
                code.Op(HelixOpCode.Call);
                code.U32(AddMethodRef(method.ResolvedBaseCtor));
            }

            // 2) Instanz-Feld-Initialisierer in this speichern.
            foreach (var (field, value) in method.InstanceInitializers)
            {
                code.Op(HelixOpCode.LdArg);
                code.U16(0); // this
                EmitExpression(value, code, RecordLine);
                code.Op(HelixOpCode.StFld);
                code.U32(AddFieldRef(field));
            }
        }
        else if (method.IsStaticConstructor)
        {
            // Statische Feld-Initialisierer.
            foreach (var (field, value) in method.StaticInitializers)
            {
                EmitExpression(value, code, RecordLine);
                code.Op(HelixOpCode.StSFld);
                code.U32(AddFieldRef(field));
            }
        }

        // ---- Rumpf ------------------------------------------------------
        EmitStatement(method.Body!, code, RecordLine);

        // Sicherstellen, dass jede Methode endet (unerreichbares Ret ist harmlos).
        code.Op(HelixOpCode.Ret);

        definition.LocalCount = Math.Max(method.TotalLocalSlots,
            method.Parameters.Count + (method.IsStatic ? 0 : 1));
        definition.MaxStack = definition.LocalCount + 64; // die VM wächst den Stapel bei Bedarf
        definition.Code = code.ToArray();
        definition.Lines = lines;
        definition.LocalNames = localNames;
        definition.SourceFiles = sourceFiles;
        return definition;
    }

    // ==================================================================
    // Anweisungen
    // ==================================================================

    /// <summary>
    /// Liefert true, wenn der Ausdruck einen Wert auf dem Stapel hinterlässt.
    /// Zuweisungen und i++/i-- verbrauchen ihren Wert selbst (v1: sie sind
    /// nur als Anweisung sinnvoll).
    /// </summary>
    private static bool LeavesValue(ExpressionSyntax expr)
        => expr is not (AssignmentExpressionSyntax or PostfixExpressionSyntax);

    private void EmitStatement(StatementSyntax statement, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        recordLine(statement.Span);

        switch (statement)
        {
            case BlockSyntax block:
                foreach (var child in block.Statements) EmitStatement(child, code, recordLine);
                break;

            case LocalDeclarationStatementSyntax local:
                {
                    foreach (var declarator in local.Declarators)
                    {
                        var localSymbol = declarator.BoundSymbol as LocalSymbol
                            ?? FindLocalForEmit(declarator.Name);
                        if (localSymbol is null) continue;

                        if (declarator.Initializer != null)
                        {
                            EmitExpression(declarator.Initializer, code, recordLine);
                        }
                        else
                        {
                            // Uninitialisierte lokale Variable auf einen definierten Wert bringen.
                            EmitDefaultForType(localSymbol.Type, code);
                        }
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)localSymbol.Slot);
                    }
                    break;
                }

            case ExpressionStatementSyntax exprStmt:
                {
                    EmitExpression(exprStmt.Expression, code, recordLine);
                    // Werte, die niemand benutzt, wieder vom Stapel nehmen –
                    // außer bei Zuweisungen/++/--, die keinen Wert hinterlassen.
                    if (LeavesValue(exprStmt.Expression) &&
                        exprStmt.Expression.BoundType != null &&
                        exprStmt.Expression.BoundType.Primitive != HelixPrimitiveKind.Void)
                    {
                        code.Op(HelixOpCode.Pop);
                    }
                    break;
                }

            case IfStatementSyntax ifStmt:
                {
                    EmitExpression(ifStmt.Condition, code, recordLine);
                    int elseLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    code.Branch(HelixOpCode.BrFalse, elseLabel);
                    EmitStatement(ifStmt.Then, code, recordLine);
                    if (ifStmt.Else != null)
                    {
                        code.Branch(HelixOpCode.Br, endLabel);
                        code.MarkLabel(elseLabel);
                        EmitStatement(ifStmt.Else, code, recordLine);
                        code.MarkLabel(endLabel);
                    }
                    else
                    {
                        code.MarkLabel(elseLabel);
                    }
                    break;
                }

            case WhileStatementSyntax whileStmt:
                {
                    int startLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    code.MarkLabel(startLabel);
                    EmitExpression(whileStmt.Condition, code, recordLine);
                    code.Branch(HelixOpCode.BrFalse, endLabel);
                    _loopStack.Add((endLabel, startLabel));
                    EmitStatement(whileStmt.Body, code, recordLine);
                    _loopStack.RemoveAt(_loopStack.Count - 1);
                    code.Branch(HelixOpCode.Br, startLabel);
                    code.MarkLabel(endLabel);
                    break;
                }

            case ForStatementSyntax forStmt:
                {
                    if (forStmt.Initializer != null) EmitStatement(forStmt.Initializer, code, recordLine);
                    int condLabel = code.NewLabel();
                    int contLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    code.MarkLabel(condLabel);
                    if (forStmt.Condition != null)
                    {
                        EmitExpression(forStmt.Condition, code, recordLine);
                        code.Branch(HelixOpCode.BrFalse, endLabel);
                    }
                    _loopStack.Add((endLabel, contLabel));
                    EmitStatement(forStmt.Body, code, recordLine);
                    _loopStack.RemoveAt(_loopStack.Count - 1);
                    code.MarkLabel(contLabel);
                    if (forStmt.Update != null)
                    {
                        EmitExpression(forStmt.Update, code, recordLine);
                        // Update-Ausdrücke (i++, i = i + 1) hinterlassen keinen Wert.
                        if (LeavesValue(forStmt.Update) &&
                            forStmt.Update.BoundType != null &&
                            forStmt.Update.BoundType.Primitive != HelixPrimitiveKind.Void)
                        {
                            code.Op(HelixOpCode.Pop);
                        }
                    }
                    code.Branch(HelixOpCode.Br, condLabel);
                    code.MarkLabel(endLabel);
                    break;
                }

            case ReturnStatementSyntax returnStmt:
                if (returnStmt.Expression != null)
                {
                    EmitExpression(returnStmt.Expression, code, recordLine);
                }
                code.Op(HelixOpCode.Ret);
                break;

            case BreakStatementSyntax:
                code.Branch(HelixOpCode.Br, _loopStack[^1].BreakLabel);
                break;

            case ContinueStatementSyntax:
                code.Branch(HelixOpCode.Br, _loopStack[^1].ContinueLabel);
                break;

            case ThrowStatementSyntax throwStmt:
                EmitExpression(throwStmt.Expression, code, recordLine);
                code.Op(HelixOpCode.Throw);
                break;

            case TryStatementSyntax tryStmt:
                EmitTry(tryStmt, code, recordLine);
                break;
        }
    }

    private void EmitTry(TryStatementSyntax tryStmt, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        int tryStart = code.Offset;
        EmitStatement(tryStmt.Body, code, recordLine);
        int tryEnd = code.Offset;

        int endLabel = code.NewLabel();
        code.Branch(HelixOpCode.Br, endLabel);

        var entries = new List<(int HandlerStart, CatchClauseSyntax Catch)>();
        foreach (var catchClause in tryStmt.Catches)
        {
            int handlerStart = code.Offset;
            entries.Add((handlerStart, catchClause));

            // Die Ausnahme-Objektreferenz liegt oben auf dem Stapel:
            // entweder in die Catch-Variable speichern oder wegwerfen.
            if (catchClause.VariableName != null)
            {
                var slot = FindLocalForEmit(catchClause.VariableName);
                if (slot != null)
                {
                    code.Op(HelixOpCode.StLoc);
                    code.U16((ushort)slot.Slot);
                }
            }
            else
            {
                code.Op(HelixOpCode.Pop);
            }
            EmitStatement(catchClause.Body, code, recordLine);
            code.Branch(HelixOpCode.Br, endLabel);
        }

        code.MarkLabel(endLabel);

        foreach (var (handlerStart, catchClause) in entries)
        {
            var entry = new ExceptionTableEntry
            {
                TryStart = tryStart,
                TryEnd = tryEnd,
                HandlerStart = handlerStart,
                HandlerStackDepth = 0, // der try-Block beginnt mit leerem Stapel (Anweisungsebene)
                CatchTypeRefIndex = -1,
            };
            if (catchClause.CatchType != null)
            {
                // Der Binder hat den Typ bereits im richtigen Namespace aufgelöst.
                if (catchClause.BoundCatchType != null)
                {
                    entry.CatchTypeRefIndex = AddTypeRef(catchClause.BoundCatchType);
                }
            }
            _currentExceptions!.Add(entry);
        }
    }

    // Die Ausnahmetabelle der aktuell emittierten Methode:
    private List<ExceptionTableEntry>? _currentExceptions;

    private LocalSymbol? FindLocalForEmit(string name)
    {
        // Der Emitter findet lokale Variablen über die LocalNameList der Methode.
        if (_currentMethodNames != null)
        {
            foreach (var (slot, localName) in _currentMethodNames)
            {
                if (localName == name) return new LocalSymbol(name, _binder.ObjectType, slot);
            }
        }
        return null;
    }

    private List<(int Slot, string Name)>? _currentMethodNames;

    // ==================================================================
    // Ausdrücke
    // ==================================================================

    private void EmitExpression(ExpressionSyntax expr, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (expr)
        {
            case LiteralExpressionSyntax literal:
                EmitConstant(expr, code);
                break;

            case IdentifierExpressionSyntax identifier:
                EmitIdentifierRead(identifier, code);
                break;

            case ThisExpressionSyntax:
            case BaseExpressionSyntax:
                code.Op(HelixOpCode.LdArg);
                code.U16(0); // this
                break;

            case UnaryExpressionSyntax unary:
                EmitExpression(unary.Operand, code, recordLine);
                if (unary.Op == UnaryOperatorKind.Not)
                {
                    // !x  ==>  x == false
                    code.Op(HelixOpCode.LdcFalse);
                    code.Op(HelixOpCode.Eq);
                }
                else
                {
                    code.Op(HelixOpCode.Neg);
                }
                break;

            case BinaryExpressionSyntax binary:
                EmitBinary(binary, code, recordLine);
                break;

            case TernaryExpressionSyntax ternary:
                {
                    EmitExpression(ternary.Condition, code, recordLine);
                    int elseLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    code.Branch(HelixOpCode.BrFalse, elseLabel);
                    EmitExpression(ternary.WhenTrue, code, recordLine);
                    code.Branch(HelixOpCode.Br, endLabel);
                    code.MarkLabel(elseLabel);
                    EmitExpression(ternary.WhenFalse, code, recordLine);
                    code.MarkLabel(endLabel);
                    break;
                }

            case AssignmentExpressionSyntax assignment:
                EmitAssignment(assignment, code, recordLine);
                break;

            case PostfixExpressionSyntax postfix:
                EmitPostfix(postfix, code, recordLine);
                break;

            case InvocationExpressionSyntax invocation:
                EmitInvocation(invocation, code, recordLine);
                break;

            case MemberAccessExpressionSyntax memberAccess:
                EmitMemberRead(memberAccess, code, recordLine);
                break;

            case ElementAccessExpressionSyntax elementAccess:
                EmitElementRead(elementAccess, code, recordLine);
                break;

            case NewObjectExpressionSyntax newObject:
                {
                    foreach (var arg in newObject.Arguments) EmitExpression(arg, code, recordLine);
                    if (newObject.BoundSymbol is MethodSymbol ctor)
                    {
                        code.Op(HelixOpCode.NewObj);
                        code.U32(AddMethodRef(ctor));
                    }
                    else
                    {
                        // Konstruktor konnte nicht aufgelöst werden: null als Ersatzwert.
                        code.Op(HelixOpCode.LdcNull);
                    }
                    break;
                }

            case ArrayCreationExpressionSyntax arrayCreation:
                EmitArrayCreation(arrayCreation, code, recordLine);
                break;

            case CastExpressionSyntax cast:
                {
                    EmitExpression(cast.Expression, code, recordLine);
                    code.Op(HelixOpCode.CastClass);
                    code.U32(AddTypeRef(cast.BoundTargetType ?? _binder.ObjectType));
                    break;
                }

            case IsExpressionSyntax isExpr:
                {
                    EmitExpression(isExpr.Expression, code, recordLine);
                    code.Op(HelixOpCode.IsInst);
                    code.U32(AddTypeRef(isExpr.BoundTargetType ?? _binder.ObjectType));
                    break;
                }

            case ParenthesizedExpressionSyntax paren:
                EmitExpression(paren.Inner, code, recordLine);
                break;
        }
    }

    private void EmitConstant(ExpressionSyntax expr, CodeBuffer code)
    {
        switch (expr)
        {
            case LiteralExpressionSyntax literal:
                switch (literal.Kind)
                {
                    case LiteralKind.Int:
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(literal.IntValue);
                        break;
                    case LiteralKind.String:
                        code.Op(HelixOpCode.LdcStr);
                        code.U32(AddString(literal.StringValue));
                        break;
                    case LiteralKind.True:
                        code.Op(HelixOpCode.LdcTrue);
                        break;
                    case LiteralKind.False:
                        code.Op(HelixOpCode.LdcFalse);
                        break;
                    case LiteralKind.Null:
                        code.Op(HelixOpCode.LdcNull);
                        break;
                }
                break;

            // Konstante Feldwerte (const) direkt einsetzen:
            case IdentifierExpressionSyntax identifier when identifier.BoundSymbol is FieldSymbol { ConstValue: not null } constField:
                EmitRawConstant(constField.ConstValue, code);
                break;
        }
    }

    private void EmitRawConstant(object? value, CodeBuffer code)
    {
        switch (value)
        {
            case int i:
                code.Op(HelixOpCode.LdcI4);
                code.I4(i);
                break;
            case bool b:
                code.Op(b ? HelixOpCode.LdcTrue : HelixOpCode.LdcFalse);
                break;
            case string s:
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(s));
                break;
            default:
                code.Op(HelixOpCode.LdcNull);
                break;
        }
    }

    private void EmitDefaultForType(TypeSymbol type, CodeBuffer code)
    {
        if (type.Primitive == HelixPrimitiveKind.Int) { code.Op(HelixOpCode.LdcI4); code.I4(0); }
        else if (type.Primitive == HelixPrimitiveKind.Bool) code.Op(HelixOpCode.LdcFalse);
        else code.Op(HelixOpCode.LdcNull);
    }

    // ------------------------------------------------------------------
    // Lesezugriffe
    // ------------------------------------------------------------------

    private void EmitIdentifierRead(IdentifierExpressionSyntax identifier, CodeBuffer code)
    {
        switch (identifier.BoundSymbol)
        {
            case LocalSymbol local:
                code.Op(HelixOpCode.LdLoc);
                code.U16((ushort)local.Slot);
                break;
            case ParameterSymbol parameter:
                code.Op(HelixOpCode.LdArg);
                code.U16((ushort)parameter.Slot);
                break;
            case FieldSymbol field:
                EmitFieldRead(field, receiverAlreadyOnStack: false, code);
                break;
            case PropertySymbol prop:
                EmitPropertyRead(prop, needsReceiver: true, code, recordLine: null);
                break;
        }
    }

    private void EmitFieldRead(FieldSymbol field, bool receiverAlreadyOnStack, CodeBuffer code)
    {
        if (field.IsConst)
        {
            EmitRawConstant(field.ConstValue, code);
            return;
        }
        if (field.IsStatic)
        {
            code.Op(HelixOpCode.LdSFld);
            code.U32(AddFieldRef(field));
            return;
        }
        if (!receiverAlreadyOnStack)
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0); // this
        }
        code.Op(HelixOpCode.LdFld);
        code.U32(AddFieldRef(field));
    }

    private void EmitPropertyRead(PropertySymbol prop, bool needsReceiver, CodeBuffer code, Action<SourceSpan>? recordLine)
    {
        if (needsReceiver && !prop.Flags.HasFlag(MemberFlags.Static))
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0); // this
        }
        code.Op(prop.Flags.HasFlag(MemberFlags.Static) ? HelixOpCode.Call : HelixOpCode.CallVirt);
        code.U32(AddMethodRef(prop.Getter!));
    }

    private void EmitMemberRead(MemberAccessExpressionSyntax memberAccess, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (memberAccess.BoundSymbol)
        {
            case FieldSymbol field:
                if (field.IsStatic) { EmitFieldRead(field, receiverAlreadyOnStack: false, code); }
                else
                {
                    EmitExpression(memberAccess.Receiver, code, recordLine);
                    EmitFieldRead(field, receiverAlreadyOnStack: true, code);
                }
                break;

            case PropertySymbol prop:
                if (prop.Flags.HasFlag(MemberFlags.Static))
                {
                    EmitPropertyRead(prop, needsReceiver: false, code, recordLine);
                }
                else
                {
                    EmitExpression(memberAccess.Receiver, code, recordLine);
                    code.Op(HelixOpCode.CallVirt);
                    code.U32(AddMethodRef(prop.Getter!));
                }
                break;

            case BuiltinMemberSymbol builtin:
                EmitBuiltinRead(builtin, memberAccess, code, recordLine);
                break;
        }
    }

    private void EmitBuiltinRead(BuiltinMemberSymbol builtin, MemberAccessExpressionSyntax memberAccess, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (builtin.Kind)
        {
            case BuiltinMemberKind.ArrayLength:
                EmitExpression(memberAccess.Receiver, code, recordLine);
                code.Op(HelixOpCode.LdLen);
                break;
        }
    }

    private void EmitElementRead(ElementAccessExpressionSyntax elementAccess, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        EmitExpression(elementAccess.Receiver, code, recordLine);
        EmitExpression(elementAccess.Index, code, recordLine);

        if (elementAccess.BoundSymbol is PropertySymbol indexer)
        {
            code.Op(HelixOpCode.CallVirt);
            code.U32(AddMethodRef(indexer.Getter!));
        }
        else
        {
            code.Op(HelixOpCode.LdElem);
        }
    }

    // ------------------------------------------------------------------
    // Binäre Ausdrücke
    // ------------------------------------------------------------------

    private void EmitBinary(BinaryExpressionSyntax binary, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (binary.Op)
        {
            case BinaryOperatorKind.AndAnd:
                {
                    EmitExpression(binary.Left, code, recordLine);
                    int endLabel = code.NewLabel();
                    code.Op(HelixOpCode.Dup);
                    code.Branch(HelixOpCode.BrFalse, endLabel);
                    code.Op(HelixOpCode.Pop);
                    EmitExpression(binary.Right, code, recordLine);
                    code.MarkLabel(endLabel);
                    break;
                }
            case BinaryOperatorKind.OrOr:
                {
                    EmitExpression(binary.Left, code, recordLine);
                    int endLabel = code.NewLabel();
                    code.Op(HelixOpCode.Dup);
                    code.Branch(HelixOpCode.BrTrue, endLabel);
                    code.Op(HelixOpCode.Pop);
                    EmitExpression(binary.Right, code, recordLine);
                    code.MarkLabel(endLabel);
                    break;
                }
            default:
                EmitExpression(binary.Left, code, recordLine);
                EmitExpression(binary.Right, code, recordLine);
                code.Op(binary.Op switch
                {
                    BinaryOperatorKind.Eq => HelixOpCode.Eq,
                    BinaryOperatorKind.Ne => HelixOpCode.Ne,
                    BinaryOperatorKind.Lt => HelixOpCode.Lt,
                    BinaryOperatorKind.Gt => HelixOpCode.Gt,
                    BinaryOperatorKind.Le => HelixOpCode.Le,
                    BinaryOperatorKind.Ge => HelixOpCode.Ge,
                    BinaryOperatorKind.Add => HelixOpCode.Add,
                    BinaryOperatorKind.Sub => HelixOpCode.Sub,
                    BinaryOperatorKind.Mul => HelixOpCode.Mul,
                    BinaryOperatorKind.Div => HelixOpCode.Div,
                    BinaryOperatorKind.Mod => HelixOpCode.Mod,
                    _ => HelixOpCode.Nop,
                });
                break;
        }
    }

    // ------------------------------------------------------------------
    // Zuweisungen
    // ------------------------------------------------------------------

    private HelixOpCode CompoundOp(AssignmentOperatorKind op) => op switch
    {
        AssignmentOperatorKind.PlusAssign => HelixOpCode.Add,
        AssignmentOperatorKind.MinusAssign => HelixOpCode.Sub,
        AssignmentOperatorKind.StarAssign => HelixOpCode.Mul,
        AssignmentOperatorKind.SlashAssign => HelixOpCode.Div,
        AssignmentOperatorKind.PercentAssign => HelixOpCode.Mod,
        _ => HelixOpCode.Nop,
    };

    private void EmitAssignment(AssignmentExpressionSyntax assignment, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        bool isCompound = assignment.Op != AssignmentOperatorKind.Assign;

        switch (assignment.Target)
        {
            case IdentifierExpressionSyntax identifier:
                EmitAssignToIdentifier(identifier, assignment, isCompound, code, recordLine);
                break;

            case MemberAccessExpressionSyntax memberAccess:
                EmitAssignToMember(memberAccess, assignment, isCompound, code, recordLine);
                break;

            case ElementAccessExpressionSyntax elementAccess:
                EmitAssignToElement(elementAccess, assignment, code, recordLine);
                break;
        }
    }

    private void EmitAssignToIdentifier(IdentifierExpressionSyntax identifier, AssignmentExpressionSyntax assignment,
        bool isCompound, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (identifier.BoundSymbol)
        {
            case LocalSymbol local:
                if (isCompound)
                {
                    code.Op(HelixOpCode.LdLoc);
                    code.U16((ushort)local.Slot);
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                }
                else
                {
                    EmitExpression(assignment.Value, code, recordLine);
                }
                code.Op(HelixOpCode.StLoc);
                code.U16((ushort)local.Slot);
                break;

            case ParameterSymbol parameter:
                if (isCompound)
                {
                    code.Op(HelixOpCode.LdArg);
                    code.U16((ushort)parameter.Slot);
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                }
                else
                {
                    EmitExpression(assignment.Value, code, recordLine);
                }
                code.Op(HelixOpCode.StArg);
                code.U16((ushort)parameter.Slot);
                break;

            case FieldSymbol field:
                if (isCompound)
                {
                    // Lädt this (falls nötig) + den alten Wert auf den Stapel.
                    EmitFieldRead(field, receiverAlreadyOnStack: false, code);
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                    // Stapel: [Empfänger, neuer Wert] – genau was StFld/StSFld erwarten.
                    if (field.IsStatic)
                    {
                        code.Op(HelixOpCode.StSFld);
                        code.U32(AddFieldRef(field));
                    }
                    else
                    {
                        code.Op(HelixOpCode.StFld);
                        code.U32(AddFieldRef(field));
                    }
                }
                else
                {
                    // Empfänger ZUERST, dann der Wert (StFld poppt value oben).
                    if (!field.IsStatic)
                    {
                        code.Op(HelixOpCode.LdArg);
                        code.U16(0); // this
                    }
                    EmitExpression(assignment.Value, code, recordLine);
                    if (field.IsStatic)
                    {
                        code.Op(HelixOpCode.StSFld);
                        code.U32(AddFieldRef(field));
                    }
                    else
                    {
                        code.Op(HelixOpCode.StFld);
                        code.U32(AddFieldRef(field));
                    }
                }
                break;

            case PropertySymbol prop:
                if (isCompound)
                {
                    EmitPropertyRead(prop, needsReceiver: true, code, recordLine);
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                }
                else
                {
                    EmitExpression(assignment.Value, code, recordLine);
                }
                EmitPropertyWrite(prop, needsReceiver: true, code);
                break;
        }
    }

    private void EmitAssignToMember(MemberAccessExpressionSyntax memberAccess, AssignmentExpressionSyntax assignment,
        bool isCompound, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (memberAccess.BoundSymbol)
        {
            case FieldSymbol field:
                if (field.IsStatic)
                {
                    if (isCompound)
                    {
                        EmitFieldRead(field, receiverAlreadyOnStack: false, code);
                        EmitExpression(assignment.Value, code, recordLine);
                        code.Op(CompoundOp(assignment.Op));
                    }
                    else
                    {
                        EmitExpression(assignment.Value, code, recordLine);
                    }
                    EmitFieldWrite(field, code);
                }
                else
                {
                    EmitExpression(memberAccess.Receiver, code, recordLine);
                    if (isCompound)
                    {
                        code.Op(HelixOpCode.Dup); // Empfänger doppelt: für LdFld und StFld
                        EmitFieldRead(field, receiverAlreadyOnStack: true, code);
                        EmitExpression(assignment.Value, code, recordLine);
                        code.Op(CompoundOp(assignment.Op));
                    }
                    else
                    {
                        EmitExpression(assignment.Value, code, recordLine);
                    }
                    code.Op(HelixOpCode.StFld);
                    code.U32(AddFieldRef(field));
                }
                break;

            case PropertySymbol prop:
                bool isStaticProp = prop.Flags.HasFlag(MemberFlags.Static);
                if (isCompound)
                {
                    if (isStaticProp)
                    {
                        EmitPropertyRead(prop, needsReceiver: false, code, recordLine);
                    }
                    else
                    {
                        EmitExpression(memberAccess.Receiver, code, recordLine);
                        code.Op(HelixOpCode.Dup); // Empfänger für get und set
                        code.Op(HelixOpCode.CallVirt);
                        code.U32(AddMethodRef(prop.Getter!));
                    }
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                }
                else
                {
                    // Empfänger zuerst (bei Instanz-Properties), dann der Wert –
                    // genau in der Reihenfolge, die der Setter erwartet.
                    if (!isStaticProp)
                    {
                        EmitExpression(memberAccess.Receiver, code, recordLine);
                    }
                    EmitExpression(assignment.Value, code, recordLine);
                }
                if (isStaticProp)
                {
                    code.Op(HelixOpCode.Call);
                    code.U32(AddMethodRef(prop.Setter!));
                }
                else
                {
                    code.Op(HelixOpCode.CallVirt);
                    code.U32(AddMethodRef(prop.Setter!));
                }
                break;
        }
    }

    private void EmitAssignToElement(ElementAccessExpressionSyntax elementAccess, AssignmentExpressionSyntax assignment,
        CodeBuffer code, Action<SourceSpan> recordLine)
    {
        EmitExpression(elementAccess.Receiver, code, recordLine);
        EmitExpression(elementAccess.Index, code, recordLine);
        EmitExpression(assignment.Value, code, recordLine);

        if (elementAccess.BoundSymbol is PropertySymbol indexer)
        {
            code.Op(HelixOpCode.CallVirt);
            code.U32(AddMethodRef(indexer.Setter!));
        }
        else
        {
            code.Op(HelixOpCode.StElem);
        }
    }

    private void EmitFieldWrite(FieldSymbol field, CodeBuffer code)
    {
        if (field.IsStatic)
        {
            code.Op(HelixOpCode.StSFld);
            code.U32(AddFieldRef(field));
        }
        else
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0); // this
            code.Op(HelixOpCode.StFld);
            code.U32(AddFieldRef(field));
        }
    }

    private void EmitPropertyWrite(PropertySymbol prop, bool needsReceiver, CodeBuffer code)
    {
        if (needsReceiver && !prop.Flags.HasFlag(MemberFlags.Static))
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0); // this
        }
        code.Op(prop.Flags.HasFlag(MemberFlags.Static) ? HelixOpCode.Call : HelixOpCode.CallVirt);
        code.U32(AddMethodRef(prop.Setter!));
    }

    // ------------------------------------------------------------------
    // Postfix (++/--) und Aufrufe
    // ------------------------------------------------------------------

    private void EmitPostfix(PostfixExpressionSyntax postfix, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        HelixOpCode op = postfix.Op == PostfixOperatorKind.Increment ? HelixOpCode.Add : HelixOpCode.Sub;

        switch (postfix.Operand)
        {
            case IdentifierExpressionSyntax identifier:
                switch (identifier.BoundSymbol)
                {
                    case LocalSymbol local:
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)local.Slot);   // alter Wert = Ergebnis
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)local.Slot);
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(1);
                        code.Op(op);
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)local.Slot);
                        break;
                    case FieldSymbol field when !field.IsStatic:
                        code.Op(HelixOpCode.LdArg);
                        code.U16(0);                    // this
                        code.Op(HelixOpCode.LdFld);
                        code.U32(AddFieldRef(field));   // alter Wert = Ergebnis
                        code.Op(HelixOpCode.LdArg);
                        code.U16(0);
                        code.Op(HelixOpCode.LdFld);
                        code.U32(AddFieldRef(field));
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(1);
                        code.Op(op);
                        code.Op(HelixOpCode.StFld);
                        code.U32(AddFieldRef(field));
                        break;
                    case FieldSymbol field:
                        code.Op(HelixOpCode.LdSFld);
                        code.U32(AddFieldRef(field));   // alter Wert = Ergebnis
                        code.Op(HelixOpCode.LdSFld);
                        code.U32(AddFieldRef(field));
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(1);
                        code.Op(op);
                        code.Op(HelixOpCode.StSFld);
                        code.U32(AddFieldRef(field));
                        break;
                }
                break;
        }
    }

    private void EmitInvocation(InvocationExpressionSyntax invocation, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        switch (invocation.BoundSymbol)
        {
            case MethodSymbol method:
                EmitMethodCall(method, invocation, code, recordLine);
                break;

            case BuiltinMemberSymbol builtin:
                EmitBuiltinCall(builtin, invocation, code, recordLine);
                break;
        }
    }

    private void EmitMethodCall(MethodSymbol method, InvocationExpressionSyntax invocation, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        if (method.IsStatic)
        {
            foreach (var arg in invocation.Arguments) EmitExpression(arg, code, recordLine);
            code.Op(HelixOpCode.Call);
            code.U32(AddMethodRef(method));
            return;
        }

        if (invocation.BoundIsBaseCall)
        {
            // base.Methode(): this + Argumente, dann nicht-virtueller Call.
            code.Op(HelixOpCode.LdArg);
            code.U16(0);
            foreach (var arg in invocation.Arguments) EmitExpression(arg, code, recordLine);
            code.Op(HelixOpCode.Call);
            code.U32(AddMethodRef(method));
            return;
        }

        // Virtueller Aufruf: Empfänger + Argumente, dann CallVirt.
        if (invocation.BoundImplicitThisCall)
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0); // this
        }
        else if (invocation.Receiver is MemberAccessExpressionSyntax memberAccess)
        {
            EmitExpression(memberAccess.Receiver, code, recordLine);
        }
        else
        {
            EmitExpression(invocation.Receiver, code, recordLine);
        }
        foreach (var arg in invocation.Arguments) EmitExpression(arg, code, recordLine);
        code.Op(HelixOpCode.CallVirt);
        code.U32(AddMethodRef(method));
    }

    private void EmitBuiltinCall(BuiltinMemberSymbol builtin, InvocationExpressionSyntax invocation, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        // Eingebaute Member (nur Array-Length) sind Properties – dieser Pfad
        // wird vom Binder gar nicht mehr freigegeben und dient nur der Sicherheit.
        if (builtin.Kind == BuiltinMemberKind.ArrayLength && invocation.Receiver is MemberAccessExpressionSyntax memberAccess)
        {
            EmitExpression(memberAccess.Receiver, code, recordLine);
            code.Op(HelixOpCode.LdLen);
        }
    }

    private void EmitArrayCreation(ArrayCreationExpressionSyntax arrayCreation, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        var elementType = _binder.TryResolveTypeName(arrayCreation.ElementType)!;
        int elemRef = AddTypeRef(elementType);

        if (arrayCreation.Size != null)
        {
            EmitExpression(arrayCreation.Size, code, recordLine);
            code.Op(HelixOpCode.NewArr);
            code.U32(elemRef);
        }
        else if (arrayCreation.Initializer != null)
        {
            code.Op(HelixOpCode.LdcI4);
            code.I4(arrayCreation.Initializer.Count);
            code.Op(HelixOpCode.NewArr);
            code.U32(elemRef);
            for (int i = 0; i < arrayCreation.Initializer.Count; i++)
            {
                code.Op(HelixOpCode.Dup);
                code.Op(HelixOpCode.LdcI4);
                code.I4(i);
                EmitExpression(arrayCreation.Initializer[i], code, recordLine);
                code.Op(HelixOpCode.StElem);
            }
        }
    }
}
