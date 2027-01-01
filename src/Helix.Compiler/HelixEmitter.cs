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

    // Break-/Continue-Ziele: Schleifen pushen beide, switch nur ein break-Ziel.
    private readonly List<int> _breakTargets = new();
    private readonly List<int> _continueTargets = new();
    // Finally-Stapel-Tiefe an jedem Break-Ziel: Ein break/continue verlässt
    // nur die try-Blöcke, die INNERHALB der Schleife/des switch liegen —
    // finallys außerhalb dürfen bei break/continue NICHT laufen (z. B. das
    // using-Close bei "using { while { break } }").
    private readonly List<int> _breakFinallyDepths = new();

    // finally-Kontext: die aktiven finally-Blöcke (innerster oben). return/
    // break/continue innerhalb eines try führen sie automatisch aus.
    private readonly List<BlockSyntax> _finallyStack = new();

    // Zusätzliche lokale Slots pro Methode (über die Binder-Slots hinaus):
    // für die Ausnahme-Ablage beim Rethrow und den Rückgabewert-Puffer.
    private int _baseLocalSlots;
    private int _extraLocalCount;
    private int _exceptionTempSlot = -1;
    private int _returnResultSlot = -1;

    /// <summary>Reserviert einen zusätzlichen lokalen Slot für diese Methode.</summary>
    private int AllocateExtraSlot() => _baseLocalSlots + _extraLocalCount++;

    public HelixEmitter(HelixBinder binder)
    {
        _binder = binder;
    }

    /// <summary>Emittiert eine komplette Klasse als Typdefinition.</summary>
    /// <summary>Wandelt ein geparstes Attribut in die serialisierbare Form (Literale only).</summary>
    private static Helix.Common.AttributeEntry AttributeFromSyntax(AttributeSyntax attribut)
    {
        var eintrag = new Helix.Common.AttributeEntry { Name = attribut.Name };
        if (attribut.Value is LiteralExpressionSyntax literal)
        {
            switch (literal.Kind)
            {
                case LiteralKind.Int: eintrag.Kind = 1; eintrag.IntValue = literal.IntValue; break;
                case LiteralKind.Long: eintrag.Kind = 1; eintrag.IntValue = (long)literal.DoubleValue; break;
                case LiteralKind.Double: eintrag.Kind = 2; eintrag.DoubleValue = literal.DoubleValue; break;
                case LiteralKind.Char: eintrag.Kind = 3; eintrag.CharValue = literal.CharValue; break;
                case LiteralKind.String: eintrag.Kind = 4; eintrag.StringValue = literal.StringValue; break;
                case LiteralKind.True: eintrag.Kind = 5; break;
                case LiteralKind.False: eintrag.Kind = 6; break;
            }
        }
        return eintrag;
    }

    public TypeDefinition EmitType(TypeSymbol type)
    {
        _typeRefMap.Clear();
        _typeRefs.Clear();
        _stringMap.Clear();
        _strings.Clear();
        _methodRefs.Clear();
        _fieldRefs.Clear();
        _breakTargets.Clear();
        _continueTargets.Clear();
        _breakFinallyDepths.Clear();

        var definition = new TypeDefinition
        {
            FullName = type.FullName,
            Flags = type.Flags,
            BaseTypeRef = type.BaseType?.FullName ?? "",
            InterfaceRefs = type.Interfaces.Select(i => i.FullName).ToList(),
            Doc = type.Declaration?.Doc ?? "",
        };
        if (type.Declaration != null)
        {
            foreach (var a in type.Declaration.Attributes)
            {
                definition.Attributes.Add(AttributeFromSyntax(a));
            }
        }

        foreach (var field in type.Fields)
        {
            var fieldDef = new FieldDefinition
            {
                Name = field.Name,
                TypeRef = field.Type.FullName,
                Flags = field.Flags,
                Constant = field.ConstValue,
                Doc = field.Doc,
            };
            fieldDef.Attributes.AddRange(field.Attributes);
            definition.Fields.Add(fieldDef);
        }

        foreach (var method in type.Methods)
        {
            definition.Methods.Add(EmitMethod(method));
        }

        foreach (var prop in type.Properties)
        {
            var propDef = new PropertyDefinition
            {
                Name = prop.Name,
                TypeRef = prop.Type.FullName,
                Flags = prop.Flags,
                GetterName = prop.Getter?.Name ?? "",
                SetterName = prop.Setter?.Name ?? "",
                Doc = prop.Doc,
            };
            propDef.Attributes.AddRange(prop.Attributes);
            definition.Properties.Add(propDef);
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

    /// <summary>
    /// Löst den Besitzer einer Member-Referenz auf: Bei generischen Instanzen
    /// zeigen Referenzen auf die Instanz statt auf die generische Definition.
    /// </summary>
    private TypeSymbol ResolveOwner(TypeSymbol owner)
        => owner.IsGenericDefinition && _ownerOverride != null ? _ownerOverride : owner;

    private int AddMethodRef(MethodSymbol method)
    {
        // Instanzierte generische Methoden referenzieren ihre Definition
        // (Typparameter-Namen), damit die Referenz zur Archiv-Definition passt.
        var quelle = method.GenericDefinition ?? method;
        _methodRefs.Add(new MethodRefEntry
        {
            TypeRefIndex = AddTypeRef(ResolveOwner(quelle.Owner)),
            Name = quelle.Name,
            ParamTypeRefIndices = quelle.Parameters.Select(p => AddTypeRef(p.Type)).ToArray(),
        });
        return _methodRefs.Count - 1;
    }

    private int AddFieldRef(FieldSymbol field)
    {
        _fieldRefs.Add(new FieldRefEntry
        {
            TypeRefIndex = AddTypeRef(ResolveOwner(field.Owner)),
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
            // Typparameter werden unter ihrem Namen ("T") serialisiert –
            // ResolveRuntimeGeneric substituiert sie bei Instanziierung.
            ReturnTypeRef = method.ReturnType.FullName,
            Flags = method.Flags,
            ParamTypeRefs = method.ParamTypeRefs,
            TypeParameters = new List<string>(method.TypeParameters),
            Doc = method.Doc,
            Attributes = new List<Helix.Common.AttributeEntry>(method.Attributes),
        };

        // Default-Werte optionaler Parameter serialisieren (für Aufrufer
        // aus anderen Archiven).
        foreach (var param in method.Parameters)
        {
            var eintrag = new ParameterDefaultValue();
            if (param.DefaultValue is LiteralExpressionSyntax literal)
            {
                switch (literal.Kind)
                {
                    case LiteralKind.Int: eintrag.Kind = 1; eintrag.IntValue = literal.IntValue; break;
                    case LiteralKind.Double: eintrag.Kind = 2; eintrag.DoubleValue = literal.DoubleValue; break;
                    case LiteralKind.Char: eintrag.Kind = 3; eintrag.IntValue = literal.CharValue; break;
                    case LiteralKind.String: eintrag.Kind = 4; eintrag.StringValue = literal.StringValue; break;
                    case LiteralKind.True: eintrag.Kind = 5; break;
                    case LiteralKind.False: eintrag.Kind = 6; break;
                    case LiteralKind.Null: eintrag.Kind = 7; break;
                }
            }
            definition.ParamDefaults.Add(eintrag);
        }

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

        // Kontext für Hilfsfunktionen (lokale Namen, Ausnahmetabelle, Extra-Slots):
        _currentMethodNames = method.LocalNameList;
        _currentExceptions = definition.Exceptions;
        _baseLocalSlots = Math.Max(method.TotalLocalSlots,
            method.Parameters.Count + (method.IsStatic ? 0 : 1));
        _extraLocalCount = 0;
        _exceptionTempSlot = -1;
        _returnResultSlot = -1;
        _closureSlot = -1;
        _closureStoreSlot = -1;
        _inClosureMethod = method.Owner != null && method.Owner.IsClosureClass;
        _closureThisField = method.ClosureThisField;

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

        // ---- Closures: Display-Instanz erzeugen + Parameter kopieren ----
        if (method.ClosureType != null && !_inClosureMethod)
        {
            // Die besitzende Methode erzeugt die Display-Instanz; alle
            // Zugriffe auf gehobene Variablen laufen über sie.
            _closureSlot = AllocateExtraSlot();
            var displayCtor = method.ClosureType.Methods.First(m => m.IsConstructor);
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(displayCtor));
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)_closureSlot);
        }
        if (method.IsIterator)
        {
            // Iterator-Markierung (MUSS erste Instruktion sein): die VM
            // verpackt beim Aufruf nur den Zustand; der Rumpf läuft im
            // eingefrorenen Frame, fortgesetzt von MoveNext. Closure-Kopien
            // entfallen (sie würden bei jedem Resume laufen).
            code.Op(HelixOpCode.GeneratorFrame);
        }
        foreach (var (field, sourceSlot) in method.ClosureFieldCopies)
        {
            if (method.IsIterator) { break; }
            // Parameter werden vom Aufrufer in Slots gelegt: einmalig in die
            // Display-Klasse kopieren (Lambda-Methoden: this ist die Instanz).
            EmitClosureInstance(code);
            code.Op(HelixOpCode.LdArg);
            code.U16((ushort)sourceSlot);
            code.Op(HelixOpCode.StFld);
            code.U32(AddFieldRef(field));
        }

        // ---- Rumpf ------------------------------------------------------
        EmitStatement(method.Body!, code, RecordLine);

        // Sicherstellen, dass jede Methode endet (unerreichbares Ret ist harmlos).
        code.Op(HelixOpCode.Ret);

        definition.LocalCount = _baseLocalSlots + _extraLocalCount;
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
    // Zuweisungen hinterlassen seit der C#-Semantik-Umstellung ihren Wert
    // (Dup vor dem Speichern) — nur Postfix-++/-- nicht.
    private static bool LeavesValue(ExpressionSyntax expr)
        => expr is not PostfixExpressionSyntax;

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
                            // int -> long/double: Repräsentation anpassen,
                            // damit die Variable wirklich den deklarierten
                            // Typ trägt (wichtig für << >>, Division, …).
                            EmitBreitenKonvertierung(localSymbol.Type, declarator.Initializer, code);
                        }
                        else
                        {
                            // Uninitialisierte lokale Variable auf einen definierten Wert bringen.
                            EmitDefaultForType(localSymbol.Type, code);
                        }
                        EmitLocalStore(localSymbol, code);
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
                    int elseLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    if (ifStmt.Condition is IsExpressionSyntax isMuster && ifStmt.BoundPatternSymbol != null)
                    {
                        // is-Muster: "x is Hund h" ->
                        // [x]; Dup; IsInst; BrFalse(else); CastClass; StLoc(h); Then.
                        EmitExpression(isMuster.Expression, code, recordLine);
                        code.Op(HelixOpCode.Dup);
                        code.Op(HelixOpCode.IsInst);
                        code.U32(AddTypeRef(isMuster.BoundTargetType!));
                        code.Branch(HelixOpCode.BrFalse, elseLabel);
                        code.Op(HelixOpCode.CastClass);
                        code.U32(AddTypeRef(isMuster.BoundTargetType!));
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)ifStmt.BoundPatternSymbol.Slot);
                    }
                    else
                    {
                        EmitExpression(ifStmt.Condition, code, recordLine);
                        code.Branch(HelixOpCode.BrFalse, elseLabel);
                    }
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
                    _breakTargets.Add(endLabel);
                    _breakFinallyDepths.Add(_finallyStack.Count);
                    _continueTargets.Add(startLabel);
                    EmitStatement(whileStmt.Body, code, recordLine);
                    _breakTargets.RemoveAt(_breakTargets.Count - 1);
                    _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                    _continueTargets.RemoveAt(_continueTargets.Count - 1);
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
                    _breakTargets.Add(endLabel);
                    _breakFinallyDepths.Add(_finallyStack.Count);
                    _continueTargets.Add(contLabel);
                    EmitStatement(forStmt.Body, code, recordLine);
                    _breakTargets.RemoveAt(_breakTargets.Count - 1);
                    _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                    _continueTargets.RemoveAt(_continueTargets.Count - 1);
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
                if (_finallyStack.Count == 0)
                {
                    if (returnStmt.Expression != null)
                    {
                        EmitExpression(returnStmt.Expression, code, recordLine);
                    }
                    code.Op(HelixOpCode.Ret);
                }
                else
                {
                    // Rückgabewert sichern, alle finallys (innen -> außen)
                    // ausführen, dann den gesicherten Wert zurückgeben.
                    if (returnStmt.Expression != null)
                    {
                        EmitExpression(returnStmt.Expression, code, recordLine);
                        if (_returnResultSlot < 0) _returnResultSlot = AllocateExtraSlot();
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)_returnResultSlot);
                    }
                    for (int i = _finallyStack.Count - 1; i >= 0; i--)
                    {
                        EmitStatement(_finallyStack[i], code, recordLine);
                    }
                    if (returnStmt.Expression != null)
                    {
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)_returnResultSlot);
                    }
                    code.Op(HelixOpCode.Ret);
                }
                break;

            case BreakStatementSyntax:
                {
                    // Nur die finallys ausführen, die der Sprung tatsächlich
                    // verlässt: die, die INNERHALB der Schleife/des switch
                    // gepusht wurden (Tiefe am Ziel-Eintritt als Grenze).
                    int grenze = _breakFinallyDepths.Count > 0 ? _breakFinallyDepths[^1] : 0;
                    for (int i = _finallyStack.Count - 1; i >= grenze; i--)
                    {
                        EmitStatement(_finallyStack[i], code, recordLine);
                    }
                    code.Branch(HelixOpCode.Br, _breakTargets[^1]);
                    break;
                }

            case ContinueStatementSyntax:
                {
                    int grenze = _breakFinallyDepths.Count > 0 ? _breakFinallyDepths[^1] : 0;
                    for (int i = _finallyStack.Count - 1; i >= grenze; i--)
                    {
                        EmitStatement(_finallyStack[i], code, recordLine);
                    }
                    code.Branch(HelixOpCode.Br, _continueTargets[^1]);
                    break;
                }

            case DoWhileStatementSyntax doWhileStmt:
                {
                    int startLabel = code.NewLabel();
                    int contLabel = code.NewLabel();
                    int endLabel = code.NewLabel();
                    code.MarkLabel(startLabel);
                    _breakTargets.Add(endLabel);
                    _breakFinallyDepths.Add(_finallyStack.Count);
                    _continueTargets.Add(contLabel);
                    EmitStatement(doWhileStmt.Body, code, recordLine);
                    _breakTargets.RemoveAt(_breakTargets.Count - 1);
                    _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                    _continueTargets.RemoveAt(_continueTargets.Count - 1);
                    code.MarkLabel(contLabel);
                    EmitExpression(doWhileStmt.Condition, code, recordLine);
                    code.Branch(HelixOpCode.BrTrue, startLabel);
                    code.MarkLabel(endLabel);
                    break;
                }

            case SwitchStatementSyntax switchStmt:
                {
                    // Bedingung in einen Extra-Slot sichern (jede case-Prüfung liest sie).
                    EmitExpression(switchStmt.Condition, code, recordLine);
                    int condSlot = AllocateExtraSlot();
                    code.Op(HelixOpCode.StLoc);
                    code.U16((ushort)condSlot);

                    int endLabel = code.NewLabel();
                    _breakTargets.Add(endLabel);
                    _breakFinallyDepths.Add(_finallyStack.Count);

                    // Prüfungsphase: jedes Label vergleichen, bei Treffer zum Body.
                    var bodyLabels = new List<int>();
                    foreach (var section in switchStmt.Sections)
                    {
                        int bodyLabel = code.NewLabel();
                        bodyLabels.Add(bodyLabel);
                        foreach (var label in section.Labels)
                        {
                            if (label.IsDefault)
                            {
                                code.Branch(HelixOpCode.Br, bodyLabel);
                                continue;
                            }
                            code.Op(HelixOpCode.LdLoc);
                            code.U16((ushort)condSlot);
                            EmitExpression(label.Value!, code, recordLine);
                            code.Op(HelixOpCode.Eq);
                            code.Branch(HelixOpCode.BrTrue, bodyLabel);
                        }
                    }
                    // Kein Treffer: ans Ende (oder default am Ende der Kette).
                    code.Branch(HelixOpCode.Br, endLabel);

                    // Die Sektionen selbst.
                    for (int i = 0; i < switchStmt.Sections.Count; i++)
                    {
                        code.MarkLabel(bodyLabels[i]);
                        foreach (var stmt in switchStmt.Sections[i].Statements)
                        {
                            EmitStatement(stmt, code, recordLine);
                        }
                        // Kein Fallthrough: automatisch zum switch-Ende.
                        code.Branch(HelixOpCode.Br, endLabel);
                    }

                    _breakTargets.RemoveAt(_breakTargets.Count - 1);
                    _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                    code.MarkLabel(endLabel);
                    break;
                }

            case ForEachStatementSyntax foreachStmt:
                {
                    var variable = foreachStmt.BoundVariable!;
                    int startLabel = code.NewLabel();
                    int contLabel = code.NewLabel();
                    int endLabel = code.NewLabel();

                    if (foreachStmt.IsArrayCollection)
                    {
                        // Array: Sammlung + Index in Extra-Slots.
                        EmitExpression(foreachStmt.Collection, code, recordLine);
                        int arrSlot = AllocateExtraSlot();
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)arrSlot);
                        int indexSlot = AllocateExtraSlot();
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(0);
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)indexSlot);

                        code.MarkLabel(startLabel);
                        // index >= length -> Ende
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)indexSlot);
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)arrSlot);
                        code.Op(HelixOpCode.LdLen);
                        code.Op(HelixOpCode.Ge);
                        code.Branch(HelixOpCode.BrTrue, endLabel);

                        // item = array[index]
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)arrSlot);
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)indexSlot);
                        code.Op(HelixOpCode.LdElem);
                        if (foreachStmt.NeedsCast)
                        {
                            code.Op(HelixOpCode.CastClass);
                            code.U32(AddTypeRef(variable.Type));
                        }
                        EmitLocalStore(variable, code);

                        _breakTargets.Add(endLabel);
                        _breakFinallyDepths.Add(_finallyStack.Count);
                        _continueTargets.Add(contLabel);
                        EmitStatement(foreachStmt.Body, code, recordLine);
                        _breakTargets.RemoveAt(_breakTargets.Count - 1);
                        _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                        _continueTargets.RemoveAt(_continueTargets.Count - 1);

                        code.MarkLabel(contLabel);
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)indexSlot);
                        code.Op(HelixOpCode.LdcI4);
                        code.I4(1);
                        code.Op(HelixOpCode.Add);
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)indexSlot);
                        code.Branch(HelixOpCode.Br, startLabel);
                        code.MarkLabel(endLabel);
                    }
                    else
                    {
                        // IEnumerable: enumerator = coll.GetEnumerator();
                        EmitExpression(foreachStmt.Collection, code, recordLine);
                        code.Op(HelixOpCode.CallVirt);
                        code.U32(AddMethodRef(foreachStmt.BoundGetEnumerator!));
                        int enumSlot = AllocateExtraSlot();
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)enumSlot);

                        code.MarkLabel(startLabel);
                        // if (!enumerator.MoveNext()) break;
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)enumSlot);
                        code.Op(HelixOpCode.CallVirt);
                        code.U32(AddMethodRef(foreachStmt.BoundMoveNext!));
                        code.Branch(HelixOpCode.BrFalse, endLabel);

                        // item = enumerator.Current
                        code.Op(HelixOpCode.LdLoc);
                        code.U16((ushort)enumSlot);
                        code.Op(HelixOpCode.CallVirt);
                        code.U32(AddMethodRef(foreachStmt.BoundGetCurrent!));
                        if (foreachStmt.NeedsCast)
                        {
                            code.Op(HelixOpCode.CastClass);
                            code.U32(AddTypeRef(variable.Type));
                        }
                        code.Op(HelixOpCode.StLoc);
                        code.U16((ushort)variable.Slot);

                        _breakTargets.Add(endLabel);
                        _breakFinallyDepths.Add(_finallyStack.Count);
                        _continueTargets.Add(contLabel);
                        EmitStatement(foreachStmt.Body, code, recordLine);
                        _breakTargets.RemoveAt(_breakTargets.Count - 1);
                        _breakFinallyDepths.RemoveAt(_breakFinallyDepths.Count - 1);
                        _continueTargets.RemoveAt(_continueTargets.Count - 1);

                        code.MarkLabel(contLabel);
                        code.Branch(HelixOpCode.Br, startLabel);
                        code.MarkLabel(endLabel);
                    }
                    break;
                }

            case ThrowStatementSyntax throwStmt:
                EmitExpression(throwStmt.Expression, code, recordLine);
                code.Op(HelixOpCode.Throw);
                break;

            case YieldReturnStatementSyntax yieldReturn:
                // yield return: Wert liefern, Frame einfrieren — MoveNext
                // setzt genau hier fort.
                EmitExpression(yieldReturn.Expression, code, recordLine);
                code.Op(HelixOpCode.YieldReturn);
                break;

            case YieldBreakStatementSyntax:
                // Iterator beenden: wie das Ende des Rumpfs behandelt.
                code.Op(HelixOpCode.Ret);
                break;

            case TryStatementSyntax tryStmt:
                EmitTry(tryStmt, code, recordLine);
                break;
        }
    }

    private void EmitTry(TryStatementSyntax tryStmt, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        BlockSyntax? finallyBlock = tryStmt.Finally;
        bool hasFinally = finallyBlock != null;

        int tryStart = code.Offset;

        // Der try-Rumpf wird mit aktiver finally-Quelle emittiert: return/
        // break/continue darin führen automatisch den finally-Code aus.
        if (hasFinally) _finallyStack.Add(finallyBlock!);
        EmitStatement(tryStmt.Body, code, recordLine);
        if (hasFinally) _finallyStack.RemoveAt(_finallyStack.Count - 1);

        // Reichweite der TYPISIERTEN Handler: nur der try-Rumpf (Ausnahmen im
        // catch-Rumpf werden von der gleichen try nicht mehr gefangen – wie in C#).
        int typedEnd = code.Offset;

        if (hasFinally)
        {
            // Normaler Pfad: finally direkt ausführen.
            EmitStatement(finallyBlock!, code, recordLine);
        }

        int endLabel = code.NewLabel();
        code.Branch(HelixOpCode.Br, endLabel);

        var entries = new List<(int HandlerStart, CatchClauseSyntax? Catch, int RangeEnd)>();
        foreach (var catchClause in tryStmt.Catches)
        {
            int handlerStart = code.Offset;
            entries.Add((handlerStart, catchClause, typedEnd));

            // Die Ausnahme-Objektreferenz liegt oben auf dem Stapel:
            // entweder in die Catch-Variable speichern oder wegwerfen.
            if (catchClause.VariableName != null)
            {
                var slot = FindLocalForEmit(catchClause.VariableName);
                if (slot != null)
                {
                    EmitLocalStore(slot, code);
                }
            }
            else
            {
                code.Op(HelixOpCode.Pop);
            }

            if (hasFinally) _finallyStack.Add(finallyBlock!);
            EmitStatement(catchClause.Body, code, recordLine);
            if (hasFinally) _finallyStack.RemoveAt(_finallyStack.Count - 1);

            if (hasFinally)
            {
                // Auch der normale Ausstieg aus dem catch führt finally aus.
                EmitStatement(finallyBlock!, code, recordLine);
            }
            code.Branch(HelixOpCode.Br, endLabel);
        }

        int allHandlersEnd = code.Offset;

        if (hasFinally)
        {
            // Fang-alles-Handler: Ausnahme sichern, finally ausführen, erneut werfen.
            int rethrowStart = code.Offset;
            if (_exceptionTempSlot < 0) _exceptionTempSlot = AllocateExtraSlot();
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)_exceptionTempSlot);
            EmitStatement(finallyBlock!, code, recordLine);
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)_exceptionTempSlot);
            code.Op(HelixOpCode.Throw);

            // Der catch-all deckt try-Rumpf UND alle Handler ab (kleinere
            // typisierte Bereiche gewinnen daher weiterhin die Auswahl).
            entries.Add((rethrowStart, null, allHandlersEnd));
        }

        code.MarkLabel(endLabel);

        foreach (var (handlerStart, catchClause, rangeEnd) in entries)
        {
            var entry = new ExceptionTableEntry
            {
                TryStart = tryStart,
                TryEnd = rangeEnd,
                HandlerStart = handlerStart,
                HandlerStackDepth = 0, // Anweisungsebene: Stapel beim Eintritt leer
                CatchTypeRefIndex = -1,
            };
            if (catchClause?.CatchType != null)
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

    // Bei generischen Instanzen: die Instanz (Refs auf die Definition zeigen
    // auf die Instanz statt auf die generische Definition).
    private TypeSymbol? _ownerOverride;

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

    // ---- Closures (erfassende Lambdas) --------------------------------
    /// <summary>Slot der Display-Instanz in besitzenden Methoden (-1 = keine).</summary>
    private int _closureSlot = -1;
    /// <summary>Temp-Slot für StFld-Umleitungen bei gehobenen Variablen.</summary>
    private int _closureStoreSlot = -1;
    /// <summary>true, wenn die aktuelle Methode eine Lambda-Methode auf einer Display-Klasse ist.</summary>
    private bool _inClosureMethod;
    /// <summary>Das this0-Feld der Display-Klasse (nur in Lambda-Methoden mit this-Capture).</summary>
    private FieldSymbol? _closureThisField;

    // ==================================================================
    // Ausdrücke
    // ==================================================================

    /// <summary>
    /// Lädt die Display-Instanz der aktuellen Methode: In Lambda-Methoden
    /// ist this die Instanz, sonst liegt sie in _closureSlot.
    /// </summary>
    private void EmitClosureInstance(CodeBuffer code)
    {
        if (_inClosureMethod)
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0);
        }
        else
        {
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)_closureSlot);
        }
    }

    /// <summary>
    /// Lädt den impliziten this-Empfänger: In Lambda-Methoden mit this-
    /// Capture steckt der ursprüngliche this in der Display-Instanz (this0).
    /// </summary>
    private void EmitImplicitThis(CodeBuffer code)
    {
        if (_inClosureMethod && _closureThisField != null)
        {
            code.Op(HelixOpCode.LdArg);
            code.U16(0);
            code.Op(HelixOpCode.LdFld);
            code.U32(AddFieldRef(_closureThisField));
            return;
        }
        code.Op(HelixOpCode.LdArg);
        code.U16(0);
    }

    /// <summary>Lädt eine lokale Variable (gehobene über die Display-Instanz).</summary>
    private void EmitLocalLoad(LocalSymbol local, CodeBuffer code)
    {
        if (local.CapturedField != null)
        {
            EmitClosureInstance(code);
            code.Op(HelixOpCode.LdFld);
            code.U32(AddFieldRef(local.CapturedField));
            return;
        }
        if (local.OutRefField != null)
        {
            // out/ref-Parameter: der Wert lebt im Value-Feld der OutRef-Box.
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)local.Slot);
            code.Op(HelixOpCode.LdFld);
            code.U32(AddFieldRef(local.OutRefField));
            return;
        }
        code.Op(HelixOpCode.LdLoc);
        code.U16((ushort)local.Slot);
    }

    /// <summary>
    /// Speichert eine lokale Variable. Gehobene Variablen: der Wert liegt
    /// oben auf dem Stapel — sichern, Empfänger laden, zurückschreiben
    /// (StFld erwartet [Empfänger, Wert]).
    /// </summary>
    private void EmitLocalStore(LocalSymbol local, CodeBuffer code)
    {
        if (local.CapturedField != null)
        {
            if (_closureStoreSlot < 0) _closureStoreSlot = AllocateExtraSlot();
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)_closureStoreSlot);
            EmitClosureInstance(code);
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)_closureStoreSlot);
            code.Op(HelixOpCode.StFld);
            code.U32(AddFieldRef(local.CapturedField));
            return;
        }
        if (local.OutRefField != null)
        {
            // Wert in die OutRef-Box schreiben: der Wert liegt oben — sichern,
            // Box laden, Wert laden, StFld ([Box, Wert]).
            if (_closureStoreSlot < 0) _closureStoreSlot = AllocateExtraSlot();
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)_closureStoreSlot);
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)local.Slot);
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)_closureStoreSlot);
            code.Op(HelixOpCode.StFld);
            code.U32(AddFieldRef(local.OutRefField));
            return;
        }
        code.Op(HelixOpCode.StLoc);
        code.U16((ushort)local.Slot);
    }

    private void EmitExpression(ExpressionSyntax expr, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        // Ausdrucksbaum (Expression<T>): statt Delegat-Bytecode entstehen
        // BCL-Knoten-Objekte ("x => x > 5" -> LambdaExpression-Baum).
        if (expr is LambdaExpressionSyntax treeLambda && treeLambda.BoundAsExpressionTree)
        {
            EmitExpressionTree(treeLambda, code, recordLine);
            return;
        }

        // Methodengruppe -> Delegat ("v = Werkzeuge.Max;"): NewDelegate.
        if (expr.BoundSymbol is DelegateConversionSymbol konvertierung)
        {
            EmitDelegateConversion(expr, konvertierung, code, recordLine);
            return;
        }

        switch (expr)
        {
            case LiteralExpressionSyntax literal:
                EmitConstant(expr, code);
                break;

            case IdentifierExpressionSyntax identifier:
                EmitIdentifierRead(identifier, code);
                break;

            case ThisExpressionSyntax thisExpr when thisExpr.BoundCapturedField != null:
                // this im Lambda: über das Display-Feld this0.
                code.Op(HelixOpCode.LdArg);
                code.U16(0);
                code.Op(HelixOpCode.LdFld);
                code.U32(AddFieldRef(thisExpr.BoundCapturedField));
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
                else if (unary.Op == UnaryOperatorKind.Tilde)
                {
                    // ~x: bitweises Nicht.
                    code.Op(HelixOpCode.Not);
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
                    if (newObject.BoundSymbol is MethodSymbol ctor)
                    {
                        EmitCallArguments(ctor, newObject.Arguments, code, recordLine);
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
                    if (cast.BoundConversion != null)
                    {
                        // Nutzerdefinierte Konvertierung: statischer Aufruf
                        // des op_Explicit/op_Implicit-Operators.
                        code.Op(HelixOpCode.Call);
                        code.U32(AddMethodRef(cast.BoundConversion));
                    }
                    else
                    {
                        code.Op(HelixOpCode.CastClass);
                        code.U32(AddTypeRef(cast.BoundTargetType ?? _binder.ObjectType));
                    }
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

            case OutArgumentSyntax outArg:
                // out/ref-Argument: die OutRef-Box erzeugen, im temp-Slot
                // halten und als Argument übergeben. Bei ref: der aktuelle
                // Wert der Ziel-Variable wird in die Box initialisiert.
                var boxTyp = outArg.BoundTempSymbol!.Type;
                var boxCtor = boxTyp.GenericDefinition!.Methods.First(m => m.IsConstructor);
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(boxCtor));
                code.Op(HelixOpCode.StLoc);
                code.U16((ushort)outArg.BoundTempSymbol.Slot);
                if (outArg.IsRef && outArg.BoundTargetSymbol != null)
                {
                    code.Op(HelixOpCode.LdLoc);
                    code.U16((ushort)outArg.BoundTempSymbol.Slot);
                    code.Op(HelixOpCode.LdLoc);
                    code.U16((ushort)outArg.BoundTargetSymbol.Slot);
                    code.Op(HelixOpCode.StFld);
                    code.U32(AddFieldRef(outArg.BoundValueField!));
                }
                code.Op(HelixOpCode.LdLoc);
                code.U16((ushort)outArg.BoundTempSymbol.Slot);
                break;
        }

        // Nutzerdefinierte implizite Konvertierung: nach dem Wert-Ausdruck
        // den op_Implicit-Aufruf anfügen (Zuweisungen, Argumente, Rückgaben).
        // Cast-Knoten behandeln ihre Konvertierung selbst (op_Explicit).
        if (expr.BoundConversion != null && expr is not CastExpressionSyntax)
        {
            code.Op(HelixOpCode.Call);
            code.U32(AddMethodRef(expr.BoundConversion));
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
                    case LiteralKind.Long:
                        code.Op(HelixOpCode.LdcI8);
                        code.I8((long)literal.DoubleValue);
                        break;
                    case LiteralKind.Double:
                        code.Op(HelixOpCode.LdcR8);
                        code.I8(BitConverter.DoubleToInt64Bits(literal.DoubleValue));
                        break;
                    case LiteralKind.Char:
                        code.Op(HelixOpCode.LdcChar);
                        code.U16((ushort)literal.CharValue);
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
            case long l:
                code.Op(HelixOpCode.LdcI8);
                code.I8(l);
                break;
            case double d:
                code.Op(HelixOpCode.LdcR8);
                code.I8(BitConverter.DoubleToInt64Bits(d));
                break;
            case char c:
                code.Op(HelixOpCode.LdcChar);
                code.U16((ushort)c);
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
        switch (type.Primitive)
        {
            case HelixPrimitiveKind.Int:
                code.Op(HelixOpCode.LdcI4);
                code.I4(0);
                break;
            case HelixPrimitiveKind.Long:
                code.Op(HelixOpCode.LdcI8);
                code.I8(0);
                break;
            case HelixPrimitiveKind.Double:
                code.Op(HelixOpCode.LdcR8);
                code.I8(0); // +0.0
                break;
            case HelixPrimitiveKind.Char:
                code.Op(HelixOpCode.LdcChar);
                code.U16(0);
                break;
            case HelixPrimitiveKind.Bool:
                code.Op(HelixOpCode.LdcFalse);
                break;
            default:
                code.Op(HelixOpCode.LdcNull);
                break;
        }
    }

    // ------------------------------------------------------------------
    // Lesezugriffe
    // ------------------------------------------------------------------

    private void EmitIdentifierRead(IdentifierExpressionSyntax identifier, CodeBuffer code)
    {
        switch (identifier.BoundSymbol)
        {
            case LocalSymbol local:
                EmitLocalLoad(local, code);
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
            EmitImplicitThis(code);
        }
        code.Op(HelixOpCode.LdFld);
        code.U32(AddFieldRef(field));
    }

    private void EmitPropertyRead(PropertySymbol prop, bool needsReceiver, CodeBuffer code, Action<SourceSpan>? recordLine)
    {
        if (needsReceiver && !prop.Flags.HasFlag(MemberFlags.Static))
        {
            EmitImplicitThis(code);
        }
        code.Op(prop.Flags.HasFlag(MemberFlags.Static) ? HelixOpCode.Call : HelixOpCode.CallVirt);
        code.U32(AddMethodRef(prop.Getter!));
    }

    private void EmitMemberRead(MemberAccessExpressionSyntax memberAccess, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        // ?. -Weiche: bei null-Empfänger liefern instanzliche Feld-/Property-
        // Zugriffe null (statische Member haben keinen Empfänger).
        if (memberAccess.IsNullConditional && memberAccess.BoundSymbol is FieldSymbol nField && !nField.IsStatic)
        {
            EmitNullConditional(memberAccess, code, recordLine, () =>
                EmitFieldRead(nField, receiverAlreadyOnStack: true, code));
            return;
        }
        if (memberAccess.IsNullConditional && memberAccess.BoundSymbol is PropertySymbol nProp
            && !nProp.Flags.HasFlag(MemberFlags.Static))
        {
            EmitNullConditional(memberAccess, code, recordLine, () =>
            {
                code.Op(HelixOpCode.CallVirt);
                code.U32(AddMethodRef(nProp.Getter!));
            });
            return;
        }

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

    /// <summary>
    /// Kopiert nach dem Aufruf die Box-Werte der out/ref-Argumente in die
    /// Ziel-Variablen ("x = box.Value" — der Desugaring-Abschluss).
    /// </summary>
    private void EmitOutKopien(InvocationExpressionSyntax invocation, CodeBuffer code)
    {
        foreach (var argument in invocation.Arguments)
        {
            if (argument is OutArgumentSyntax outArg
                && outArg.BoundTempSymbol != null && outArg.BoundTargetSymbol != null
                && outArg.BoundValueField != null)
            {
                code.Op(HelixOpCode.LdLoc);
                code.U16((ushort)outArg.BoundTempSymbol.Slot);
                code.Op(HelixOpCode.LdFld);
                code.U32(AddFieldRef(outArg.BoundValueField));
                code.Op(HelixOpCode.StLoc);
                code.U16((ushort)outArg.BoundTargetSymbol.Slot);
            }
        }
    }

    /// <summary>
    /// Null-conditional-Weiche: [Empfänger]; Dup; BrFalse(null); <Zugriff>;
    /// Br(end); null: Pop + LdcNull; end. Der Zugriff liest den Empfänger
    /// vom Stack (receiverAlreadyOnStack-Konvention).
    /// </summary>
    private void EmitNullConditional(MemberAccessExpressionSyntax memberAccess, CodeBuffer code,
        Action<SourceSpan> recordLine, Action emitZugriff)
    {
        EmitExpression(memberAccess.Receiver, code, recordLine);
        int nullMarke = code.NewLabel();
        int endMarke = code.NewLabel();
        code.Op(HelixOpCode.Dup);
        code.Op(HelixOpCode.LdcNull);
        code.Op(HelixOpCode.Eq);
        code.Branch(HelixOpCode.BrTrue, nullMarke);
        emitZugriff();
        code.Branch(HelixOpCode.Br, endMarke);
        code.MarkLabel(nullMarke);
        code.Op(HelixOpCode.Pop);
        code.Op(HelixOpCode.LdcNull);
        code.MarkLabel(endMarke);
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
            case BinaryOperatorKind.NullCoalescing:
                {
                    // "links ?? rechts": Null-Vergleich (die Branches prüfen
                    // is true — Objekt-Werte brauchen den expliziten Eq).
                    EmitExpression(binary.Left, code, recordLine);
                    int nullMarke = code.NewLabel();
                    int endMarke = code.NewLabel();
                    code.Op(HelixOpCode.Dup);
                    code.Op(HelixOpCode.LdcNull);
                    code.Op(HelixOpCode.Eq);
                    code.Branch(HelixOpCode.BrTrue, nullMarke);
                    code.Branch(HelixOpCode.Br, endMarke);
                    code.MarkLabel(nullMarke);
                    code.Op(HelixOpCode.Pop);
                    EmitExpression(binary.Right, code, recordLine);
                    code.MarkLabel(endMarke);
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
                if (binary.BoundOperator != null)
                {
                    // Überladener Operator: statischer Aufruf mit beiden Operanden.
                    code.Op(HelixOpCode.Call);
                    code.U32(AddMethodRef(binary.BoundOperator));
                }
                else
                {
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
                        BinaryOperatorKind.Shl => HelixOpCode.Shl,
                        BinaryOperatorKind.Shr => HelixOpCode.Shr,
                        BinaryOperatorKind.BitAnd => HelixOpCode.And,
                        BinaryOperatorKind.BitOr => HelixOpCode.Or,
                        BinaryOperatorKind.BitXor => HelixOpCode.Xor,
                        _ => HelixOpCode.Nop,
                    });
                }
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

    /// <summary>
    /// Fügt eine implizite Repräsentations-Umwandlung ein, wenn ein Wert
    /// einem breiteren Zieltyp zugewiesen wird (int/byte/char → long,
    /// int/byte/char/long → double). Die VM speichert Werte dynamisch –
    /// ohne Cast würde eine long-Variable mit einem int weiterarbeiten
    /// (falsche Verschiebe-Masken, int-Überlauf bei Arithmetik).
    /// </summary>
    private void EmitBreitenKonvertierung(TypeSymbol? ziel, ExpressionSyntax wert, CodeBuffer code)
    {
        if (ziel is null || wert.BoundType is null) return;
        var von = wert.BoundType.Primitive;
        // char -> int: Ohne Cast bliebe der geboxte char in der int-Variablen
        // (Dynamik!) und würde bei typisierten Zugriffen (z. B. byte[]-Inhalte)
        // mit dem falschen .NET-Typ landen.
        if (ziel.FullName == "int" && von == HelixPrimitiveKind.Char)
        {
            code.Op(HelixOpCode.CastClass);
            code.U32(AddTypeRef(_binder.IntType));
        }
        if (ziel.FullName == "long"
            && von is HelixPrimitiveKind.Int or HelixPrimitiveKind.Byte or HelixPrimitiveKind.Char)
        {
            code.Op(HelixOpCode.CastClass);
            code.U32(AddTypeRef(_binder.LongType));
        }
        else if (ziel.FullName == "double"
            && von is HelixPrimitiveKind.Int or HelixPrimitiveKind.Byte
                or HelixPrimitiveKind.Char or HelixPrimitiveKind.Long)
        {
            code.Op(HelixOpCode.CastClass);
            code.U32(AddTypeRef(_binder.DoubleType));
        }
    }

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
                    EmitLocalLoad(local, code);
                    EmitExpression(assignment.Value, code, recordLine);
                    code.Op(CompoundOp(assignment.Op));
                    code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
                    EmitLocalStore(local, code);
                    code.Op(HelixOpCode.Pop);
                }
                else
                {
                    EmitExpression(assignment.Value, code, recordLine);
                    // int -> long/double: Repräsentation anpassen (siehe oben).
                    EmitBreitenKonvertierung(local.Type, assignment.Value, code);
                    code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
                    EmitLocalStore(local, code);
                }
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
                    EmitBreitenKonvertierung(parameter.Type, assignment.Value, code);
                }
                code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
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
                else if (field.IsStatic)
                {
                    EmitExpression(assignment.Value, code, recordLine);
                    EmitBreitenKonvertierung(field.Type, assignment.Value, code);
                    code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
                    code.Op(HelixOpCode.StSFld);
                    code.U32(AddFieldRef(field));
                }
                else
                {
                    // Implizit this: Empfänger zuerst, dann der Wert
                    // (StFld poppt Wert + Empfänger). Dup2 verdoppelt beide,
                    // das letzte Pop nimmt den doppelten Empfänger zurück.
                    EmitImplicitThis(code);
                    EmitExpression(assignment.Value, code, recordLine);
                    EmitBreitenKonvertierung(field.Type, assignment.Value, code);
                    code.Op(HelixOpCode.Dup2);
                    code.Op(HelixOpCode.StFld);
                    code.U32(AddFieldRef(field));
                    code.Op(HelixOpCode.Pop);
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
                    code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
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
                    code.Op(HelixOpCode.Dup2); // Wert + Empfänger doppelt
                    code.Op(HelixOpCode.StFld);
                    code.U32(AddFieldRef(field));
                    code.Op(HelixOpCode.Pop);  // doppelten Empfänger entfernen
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
                    code.Op(HelixOpCode.Dup); // Zuweisung als Ausdruck: Wert bleibt
                    code.Op(HelixOpCode.Call);
                    code.U32(AddMethodRef(prop.Setter!));
                }
                else
                {
                    // CallVirt poppt Argument + Empfänger: Dup2, dann den
                    // doppelten Empfänger abziehen.
                    code.Op(HelixOpCode.Dup2);
                    code.Op(HelixOpCode.CallVirt);
                    code.U32(AddMethodRef(prop.Setter!));
                    code.Op(HelixOpCode.Pop);
                }
                break;
        }
    }

    private void EmitAssignToElement(ElementAccessExpressionSyntax elementAccess, AssignmentExpressionSyntax assignment,
        CodeBuffer code, Action<SourceSpan> recordLine)
    {
        bool isCompound = assignment.Op != AssignmentOperatorKind.Assign;
        var indexer = elementAccess.BoundSymbol as PropertySymbol;

        // Empfänger und Index liegen nach dem Dup2 doppelt auf dem Stapel:
        // einmal für das Lesen (compound) bzw. den Store, einmal für den Store.
        EmitExpression(elementAccess.Receiver, code, recordLine);
        EmitExpression(elementAccess.Index, code, recordLine);
        code.Op(HelixOpCode.Dup2); // [recv, idx, recv, idx]

        if (isCompound)
        {
            // Alten Wert lesen (für den Compound-Operator).
            if (indexer != null)
            {
                code.Op(HelixOpCode.CallVirt);
                code.U32(AddMethodRef(indexer.Getter!));
            }
            else
            {
                code.Op(HelixOpCode.LdElem);
            }

            EmitExpression(assignment.Value, code, recordLine);
            code.Op(CompoundOp(assignment.Op));

            // Ergebnis in einen Temp-Slot sichern (kein Dup3 vorhanden).
            int temp = AllocateExtraSlot();
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)temp);

            // Normal speichern (Empfänger + Index liegen noch doppelt bereit).
            code.Op(HelixOpCode.Dup2); // [recv, idx, recv, idx]
            if (indexer != null)
            {
                code.Op(HelixOpCode.LdLoc);
                code.U16((ushort)temp);
                code.Op(HelixOpCode.CallVirt);
                code.U32(AddMethodRef(indexer.Setter!));
            }
            else
            {
                code.Op(HelixOpCode.LdLoc);
                code.U16((ushort)temp);
                code.Op(HelixOpCode.StElem);
            }
            code.Op(HelixOpCode.Pop); // [recv, idx] -> [recv]
            code.Op(HelixOpCode.Pop); // [recv] -> []

            // Ergebnis als Ausdruckswert.
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)temp);
        }
        else
        {
            // Wert pushen und speichern; danach liegt [recv, idx] oben —
            // der Reload liefert den zugewiesenen Wert.
            EmitExpression(assignment.Value, code, recordLine);
            if (indexer != null)
            {
                code.Op(HelixOpCode.CallVirt);
                code.U32(AddMethodRef(indexer.Setter!));
            }
            else
            {
                code.Op(HelixOpCode.StElem);
            }

            if (indexer != null)
            {
                code.Op(HelixOpCode.CallVirt);
                code.U32(AddMethodRef(indexer.Getter!));
            }
            else
            {
                code.Op(HelixOpCode.LdElem);
            }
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
            EmitImplicitThis(code);
            code.Op(HelixOpCode.StFld);
            code.U32(AddFieldRef(field));
        }
    }

    private void EmitPropertyWrite(PropertySymbol prop, bool needsReceiver, CodeBuffer code)
    {
        if (needsReceiver && !prop.Flags.HasFlag(MemberFlags.Static))
        {
            EmitImplicitThis(code);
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
        bool isDouble = postfix.BoundType?.Primitive == HelixPrimitiveKind.Double;

        void EmitOne(CodeBuffer cb)
        {
            if (isDouble)
            {
                cb.Op(HelixOpCode.LdcR8);
                cb.I8(BitConverter.DoubleToInt64Bits(1.0));
            }
            else
            {
                cb.Op(HelixOpCode.LdcI4);
                cb.I4(1);
            }
        }

        switch (postfix.Operand)
        {
            case IdentifierExpressionSyntax identifier:
                switch (identifier.BoundSymbol)
                {
                    case LocalSymbol local:
                        EmitLocalLoad(local, code);     // alter Wert = Ergebnis
                        EmitLocalLoad(local, code);
                        EmitOne(code);
                        code.Op(op);
                        EmitLocalStore(local, code);
                        break;
                    case FieldSymbol field when !field.IsStatic:
                        EmitImplicitThis(code);
                        code.Op(HelixOpCode.LdFld);
                        code.U32(AddFieldRef(field));   // alter Wert = Ergebnis
                        EmitImplicitThis(code);
                        code.Op(HelixOpCode.LdFld);
                        code.U32(AddFieldRef(field));
                        EmitOne(code);
                        code.Op(op);
                        code.Op(HelixOpCode.StFld);
                        code.U32(AddFieldRef(field));
                        break;
                    case FieldSymbol field:
                        code.Op(HelixOpCode.LdSFld);
                        code.U32(AddFieldRef(field));   // alter Wert = Ergebnis
                        code.Op(HelixOpCode.LdSFld);
                        code.U32(AddFieldRef(field));
                        EmitOne(code);
                        code.Op(op);
                        code.Op(HelixOpCode.StSFld);
                        code.U32(AddFieldRef(field));
                        break;
                }
                break;
        }
    }

    /// <summary>
    /// Erzeugt einen Delegaten: Bei Instanzmethoden zuerst den Empfänger
    /// auf den Stapel legen, dann NewDelegate mit der Methodenreferenz.
    /// </summary>
    private void EmitDelegateConversion(ExpressionSyntax node, DelegateConversionSymbol konvertierung,
        CodeBuffer code, Action<SourceSpan> recordLine)
    {
        if (!konvertierung.Method.IsStatic)
        {
            if (node is MemberAccessExpressionSyntax memberAccess)
            {
                EmitExpression(memberAccess.Receiver, code, recordLine);
            }
            else if (konvertierung.Method.Owner.IsClosureClass)
            {
                // Lambda-Delegat: die Display-Instanz ist das Target.
                EmitClosureInstance(code);
            }
            else
            {
                // Unqualifizierte Instanzmethode: implizit this (im Lambda
                // über das Display-Feld this0).
                EmitImplicitThis(code);
            }
        }
        code.Op(HelixOpCode.NewDelegate);
        code.U32(AddMethodRef(konvertierung.Method));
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

    /// <summary>
    /// Emittiert die Aufruf-Argumente vollständig: Bei params-Methoden wird
    /// der Rest als Array gebaut, bei optionalen Parametern werden fehlende
    /// Argumente mit ihren Literal-Defaults gefüllt.
    /// </summary>
    private void EmitCallArguments(MethodSymbol method, IList<ExpressionSyntax> arguments,
        CodeBuffer code, Action<SourceSpan> recordLine)
    {
        if (method.IsParams)
        {
            int feste = method.Parameters.Count - 1;
            for (int i = 0; i < feste; i++) EmitExpression(arguments[i], code, recordLine);

            var elementTyp = method.Parameters[^1].Type.ElementType!;
            int rest = Math.Max(0, arguments.Count - feste);
            code.Op(HelixOpCode.LdcI4);
            code.I4(rest);
            code.Op(HelixOpCode.NewArr);
            code.U32(AddTypeRef(elementTyp));
            for (int j = 0; j < rest; j++)
            {
                code.Op(HelixOpCode.Dup);
                code.Op(HelixOpCode.LdcI4);
                code.I4(j);
                EmitExpression(arguments[feste + j], code, recordLine);
                code.Op(HelixOpCode.StElem);
            }
            return;
        }

        for (int i = 0; i < method.Parameters.Count; i++)
        {
            var parameter = method.Parameters[i];
            if (i < arguments.Count)
            {
                var argument = arguments[i];
                EmitExpression(argument, code, recordLine);
                // int -> long/double-Parameter: Repräsentation anpassen.
                EmitBreitenKonvertierung(parameter.Type, argument, code);
            }
            else if (parameter.DefaultValue is LiteralExpressionSyntax defaultValue)
            {
                // Optionale Parameter: Default-Wert als Konstante.
                EmitConstant(defaultValue, code);
            }
        }
    }

    private void EmitMethodCall(MethodSymbol method, InvocationExpressionSyntax invocation, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        // Delegat-Aufruf: die Signatur kommt vom Delegatentyp (.invoke);
        // die VM holt sich die echte Methode aus dem Delegaten-Objekt.
        if (method.Owner.IsDelegateType)
        {
            // Stapelreihenfolge: Argumente, dann der Delegat selbst oben.
            EmitCallArguments(method, invocation.Arguments, code, recordLine);
            if (invocation.BoundImplicitThisCall)
            {
                code.Op(HelixOpCode.LdArg);
                code.U16(0);
            }
            else if (invocation.Receiver is MemberAccessExpressionSyntax memberAccess)
            {
                EmitExpression(memberAccess.Receiver, code, recordLine);
            }
            else
            {
                EmitExpression(invocation.Receiver, code, recordLine);
            }
            code.Op(HelixOpCode.CallDelegate);
            return;
        }

        if (method.IsStatic)
        {
            EmitCallArguments(method, invocation.Arguments, code, recordLine);
            code.Op(HelixOpCode.Call);
            code.U32(AddMethodRef(method));
            EmitOutKopien(invocation, code);
            return;
        }

        if (invocation.BoundIsBaseCall)
        {
            // base.Methode(): this + Argumente, dann nicht-virtueller Call.
            code.Op(HelixOpCode.LdArg);
            code.U16(0);
            EmitCallArguments(method, invocation.Arguments, code, recordLine);
            code.Op(HelixOpCode.Call);
            code.U32(AddMethodRef(method));
            EmitOutKopien(invocation, code);
            return;
        }

        // Virtueller Aufruf: Empfänger + Argumente, dann CallVirt.
        // ?. -Weiche: "x?.Methode()" — bei null-Empfänger liefert der Aufruf
        // null (die Argumente werden erst nach der Weiche emittiert).
        if (invocation.Receiver is MemberAccessExpressionSyntax nullMa && nullMa.IsNullConditional)
        {
            EmitExpression(nullMa.Receiver, code, recordLine);
            int nullMarke = code.NewLabel();
            int endMarke = code.NewLabel();
            code.Op(HelixOpCode.Dup);
            code.Op(HelixOpCode.LdcNull);
            code.Op(HelixOpCode.Eq);
            code.Branch(HelixOpCode.BrTrue, nullMarke);
            EmitCallArguments(method, invocation.Arguments, code, recordLine);
            code.Op(HelixOpCode.CallVirt);
            code.U32(AddMethodRef(method));
            code.Branch(HelixOpCode.Br, endMarke);
            code.MarkLabel(nullMarke);
            code.Op(HelixOpCode.Pop);
            code.Op(HelixOpCode.LdcNull);
            code.MarkLabel(endMarke);
            return;
        }

        if (invocation.BoundImplicitThisCall)
        {
            EmitImplicitThis(code);
        }
        else if (invocation.Receiver is MemberAccessExpressionSyntax memberAccess)
        {
            EmitExpression(memberAccess.Receiver, code, recordLine);
        }
        else
        {
            EmitExpression(invocation.Receiver, code, recordLine);
        }
        EmitCallArguments(method, invocation.Arguments, code, recordLine);
        code.Op(HelixOpCode.CallVirt);
        code.U32(AddMethodRef(method));
        EmitOutKopien(invocation, code);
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
        var elementType = arrayCreation.BoundElementType ?? _binder.TryResolveTypeName(arrayCreation.ElementType)!;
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

    // ==================================================================
    // Ausdrucksbäume (Expression<T>): Statt Bytecode entstehen BCL-Knoten
    // ==================================================================

    private readonly Dictionary<string, MethodSymbol> _expressionCtorCache = new();
    private readonly Dictionary<string, int> _expressionTypeValueCache = new();

    /// <summary>Löst den Konstruktor einer Expression-Knoten-Klasse auf (gecacht).</summary>
    private MethodSymbol ExpressionCtor(string klassenName)
    {
        if (_expressionCtorCache.TryGetValue(klassenName, out var vorhanden)) return vorhanden;
        var typ = _binder.ResolveWrittenName("System.Linq.Expressions." + klassenName, "", new List<string>())!;
        var ctor = typ.Methods.First(m => m.IsConstructor);
        _expressionCtorCache[klassenName] = ctor;
        return ctor;
    }

    /// <summary>Lädt einen ExpressionType-Wert (enum-Feld, gecacht).</summary>
    private void EmitExpressionTypeArg(string enumName, CodeBuffer code)
    {
        if (!_expressionTypeValueCache.TryGetValue(enumName, out var wert))
        {
            var typ = _binder.ResolveWrittenName("System.Linq.Expressions.ExpressionType", "", new List<string>());
            if (typ == null)
            {
                throw new InvalidOperationException($"ExpressionType-Aufloesung fehlgeschlagen (enumName={enumName})");
            }
            var feld = typ.FindField(enumName);
            if (feld == null)
            {
                throw new InvalidOperationException($"ExpressionType-Feld fehlt: {enumName} in {typ.FullName} (Felder: {string.Join(", ", typ.Fields.Select(f => f.Name))})");
            }
            wert = (int)feld.ConstValue!;
            _expressionTypeValueCache[enumName] = wert;
        }
        code.Op(HelixOpCode.LdcI4);
        code.I4(wert);
    }

    /// <summary>
    /// Baut den kompletten Ausdrucksbaum eines Lambdas: Parameter-Knoten
    /// (identitätsstabil in Extra-Slots), Parameter-Array, Körper-Baum und
    /// die Expression&lt;T&gt;-Wurzel.
    /// </summary>
    private void EmitExpressionTree(LambdaExpressionSyntax lambda, CodeBuffer code, Action<SourceSpan> recordLine)
    {
        var konvertierung = (DelegateConversionSymbol)lambda.BoundSymbol!;
        var methode = konvertierung.Method;
        var paramTyp = _binder.ResolveWrittenName("System.Linq.Expressions.ParameterExpression", "", new List<string>())!;
        var paramSlots = new List<int>();

        // 1) Parameter-Knoten erzeugen (je ein NewObj, in Extra-Slots gesichert).
        foreach (var parameter in methode.Parameters)
        {
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(parameter.Name));
            EmitExpressionTypeArg("Parameter", code);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(parameter.Type.FullName));
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(ExpressionCtor("ParameterExpression")));
            int slot = AllocateExtraSlot();
            code.Op(HelixOpCode.StLoc);
            code.U16((ushort)slot);
            paramSlots.Add(slot);
        }

        // 2) Parameter-Array.
        code.Op(HelixOpCode.LdcI4);
        code.I4(paramSlots.Count);
        code.Op(HelixOpCode.NewArr);
        code.U32(AddTypeRef(paramTyp));
        for (int i = 0; i < paramSlots.Count; i++)
        {
            code.Op(HelixOpCode.Dup);
            code.Op(HelixOpCode.LdcI4);
            code.I4(i);
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)paramSlots[i]);
            code.Op(HelixOpCode.StElem);
        }

        // 3) Körper-Baum.
        EmitTreeExpression(lambda.ExpressionBody!, code, recordLine, methode, paramSlots);

        // 4) Wurzel: Expression<T> (nodeType = Lambda, typeName = Delegattyp).
        EmitExpressionTypeArg("Lambda", code);
        code.Op(HelixOpCode.LdcStr);
        code.U32(AddString(lambda.BoundType?.FullName ?? "object"));
        code.Op(HelixOpCode.NewObj);
        code.U32(AddMethodRef(ExpressionTreeCtor(lambda)));
    }

    /// <summary>Der Konstruktor der Expression&lt;T&gt;-Wurzel-Klasse.</summary>
    private MethodSymbol ExpressionTreeCtor(LambdaExpressionSyntax lambda)
    {
        var ziel = lambda.BoundExpressionTreeTarget!;
        var definition = ziel.GenericDefinition!;
        return definition.Methods.First(m => m.IsConstructor);
    }

    /// <summary>
    /// Übersetzt einen gebundenen Ausdruck rekursiv in Knoten-Objekte. Die
    /// Bindung (BoundSymbol/BoundType) liefert alle Metadaten; die Laufzeit
    /// arbeitet typgelöscht.
    /// </summary>
    private void EmitTreeExpression(ExpressionSyntax expr, CodeBuffer code, Action<SourceSpan> recordLine,
        MethodSymbol lambdaMethode, List<int> paramSlots)
    {
        string typeName = expr.BoundType?.FullName ?? "object";

        switch (expr)
        {
            case LiteralExpressionSyntax:
                EmitConstant(expr, code);
                EmitExpressionTypeArg("Constant", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("ConstantExpression")));
                break;

            case IdentifierExpressionSyntax identifier:
                EmitTreeIdentifier(identifier, code, lambdaMethode, paramSlots);
                break;

            case ThisExpressionSyntax:
                // this im Baum: die this0-Kette (die Umgebung-Instanz).
                EmitEnvironmentThis(code, lambdaMethode);
                break;

            case MemberAccessExpressionSyntax memberAccess:
                if (memberAccess.BoundSymbol is FieldSymbol memberFeld)
                {
                    EmitTreeExpression(memberAccess.Receiver, code, recordLine, lambdaMethode, paramSlots);
                    code.Op(HelixOpCode.LdcStr);
                    code.U32(AddString(memberFeld.Name));
                    EmitExpressionTypeArg("MemberAccess", code);
                    code.Op(HelixOpCode.LdcStr);
                    code.U32(AddString(typeName));
                    code.Op(HelixOpCode.NewObj);
                    code.U32(AddMethodRef(ExpressionCtor("MemberExpression")));
                    break;
                }
                if (memberAccess.BoundSymbol is PropertySymbol memberProp)
                {
                    EmitTreeExpression(memberAccess.Receiver, code, recordLine, lambdaMethode, paramSlots);
                    code.Op(HelixOpCode.LdcStr);
                    code.U32(AddString(memberProp.Name));
                    EmitExpressionTypeArg("MemberAccess", code);
                    code.Op(HelixOpCode.LdcStr);
                    code.U32(AddString(typeName));
                    code.Op(HelixOpCode.NewObj);
                    code.U32(AddMethodRef(ExpressionCtor("MemberExpression")));
                    break;
                }
                break;

            case InvocationExpressionSyntax invocation:
                EmitTreeInvocation(invocation, code, recordLine, lambdaMethode, paramSlots);
                break;

            case BinaryExpressionSyntax binary:
                EmitTreeExpression(binary.Left, code, recordLine, lambdaMethode, paramSlots);
                EmitTreeExpression(binary.Right, code, recordLine, lambdaMethode, paramSlots);
                EmitBinaryTypeArg(binary.Op, code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("BinaryExpression")));
                break;

            case UnaryExpressionSyntax unary:
                EmitTreeExpression(unary.Operand, code, recordLine, lambdaMethode, paramSlots);
                if (unary.Op == UnaryOperatorKind.Not || unary.Op == UnaryOperatorKind.Tilde)
                {
                    EmitExpressionTypeArg("Not", code);
                }
                else
                {
                    EmitExpressionTypeArg("Negate", code);
                }
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("UnaryExpression")));
                break;

            case TernaryExpressionSyntax ternary:
                EmitTreeExpression(ternary.Condition, code, recordLine, lambdaMethode, paramSlots);
                EmitTreeExpression(ternary.WhenTrue, code, recordLine, lambdaMethode, paramSlots);
                EmitTreeExpression(ternary.WhenFalse, code, recordLine, lambdaMethode, paramSlots);
                EmitExpressionTypeArg("Conditional", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("ConditionalExpression")));
                break;

            case IsExpressionSyntax isExpr:
                EmitTreeExpression(isExpr.Expression, code, recordLine, lambdaMethode, paramSlots);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(isExpr.BoundTargetType?.FullName ?? "object"));
                EmitExpressionTypeArg("TypeIs", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("TypeBinaryExpression")));
                break;

            case CastExpressionSyntax cast:
                EmitTreeExpression(cast.Expression, code, recordLine, lambdaMethode, paramSlots);
                EmitExpressionTypeArg("Convert", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(cast.BoundTargetType?.FullName ?? "object"));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("UnaryExpression")));
                break;

            case ElementAccessExpressionSyntax elementAccess:
                EmitTreeExpression(elementAccess.Receiver, code, recordLine, lambdaMethode, paramSlots);
                EmitTreeArguments(new List<ExpressionSyntax> { elementAccess.Index }, code, recordLine,
                    lambdaMethode, paramSlots);
                EmitExpressionTypeArg("Index", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("IndexExpression")));
                break;

            case NewObjectExpressionSyntax newObject:
                EmitTreeArguments(newObject.Arguments, code, recordLine, lambdaMethode, paramSlots);
                EmitExpressionTypeArg("New", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("NewExpression")));
                break;

            case ArrayCreationExpressionSyntax arrayCreation:
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(arrayCreation.BoundElementType?.FullName ?? "object"));
                if (arrayCreation.Size != null)
                {
                    EmitTreeExpression(arrayCreation.Size, code, recordLine, lambdaMethode, paramSlots);
                    code.Op(HelixOpCode.LdcNull);
                }
                else
                {
                    code.Op(HelixOpCode.LdcNull);
                    EmitTreeArguments(arrayCreation.Initializer ?? new List<ExpressionSyntax>(), code, recordLine,
                        lambdaMethode, paramSlots);
                }
                EmitExpressionTypeArg("NewArray", code);
                code.Op(HelixOpCode.LdcStr);
                code.U32(AddString(typeName));
                code.Op(HelixOpCode.NewObj);
                code.U32(AddMethodRef(ExpressionCtor("NewArrayExpression")));
                break;
        }
    }

    /// <summary>Identifier im Baum: Parameter-Knoten (Slot), erfasste Variable oder
    /// implizites this-Feld — jeweils als Member über die Display-Instanz.</summary>
    private void EmitTreeIdentifier(IdentifierExpressionSyntax identifier, CodeBuffer code,
        MethodSymbol lambdaMethode, List<int> paramSlots)
    {
        // Parameter der Lambda-Ebene: die Parameter-LOCALS tragen IsParameter
        // und Slot >= 1 (this = Slot 0) — der Knoten liegt in paramSlots[idx].
        if (identifier.BoundSymbol is LocalSymbol parameterLocal && parameterLocal.IsParameter
            && parameterLocal.Slot >= 1 && parameterLocal.Slot - 1 < paramSlots.Count)
        {
            code.Op(HelixOpCode.LdLoc);
            code.U16((ushort)paramSlots[parameterLocal.Slot - 1]);
            return;
        }
        // Implizites this-Feld: die this0-Kette (das Feld liegt auf der
        // UMGEBUNGS-Instanz, nicht auf der Display-Klasse).
        if (identifier.BoundSymbol is FieldSymbol feld)
        {
            EmitEnvironmentThis(code, lambdaMethode);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(feld.Name));
            EmitExpressionTypeArg("MemberAccess", code);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(identifier.BoundType?.FullName ?? "object"));
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(ExpressionCtor("MemberExpression")));
            return;
        }
        // Erfasste Variable: Feld der Display-Klasse (wie .NET: Closure-Feld).
        if (identifier.BoundSymbol is LocalSymbol local && local.CapturedField != null)
        {
            EmitClosureConstant(code, lambdaMethode);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(local.CapturedField.Name));
            EmitExpressionTypeArg("MemberAccess", code);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(identifier.BoundType?.FullName ?? "object"));
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(ExpressionCtor("MemberExpression")));
        }
    }

    /// <summary>Das Ziel eines Aufrufs im Baum: null (statisch), Constant der
    /// Display-Instanz (implizites this) oder der Empfänger-Baum.</summary>
    private void EmitTreeCallTarget(InvocationExpressionSyntax invocation, MethodSymbol method,
        CodeBuffer code, Action<SourceSpan> recordLine, MethodSymbol lambdaMethode, List<int> paramSlots)
    {
        if (method.IsStatic)
        {
            code.Op(HelixOpCode.LdcNull);
            return;
        }
        if (invocation.BoundImplicitThisCall)
        {
            // this der Umgebung (this0-Kette) — die Methode liegt auf der
            // Umgebung-Klasse, nicht auf der Display-Klasse.
            EmitEnvironmentThis(code, lambdaMethode);
            return;
        }
        if (invocation.Receiver is MemberAccessExpressionSyntax memberAccess)
        {
            EmitTreeExpression(memberAccess.Receiver, code, recordLine, lambdaMethode, paramSlots);
            return;
        }
        EmitTreeExpression(invocation.Receiver, code, recordLine, lambdaMethode, paramSlots);
    }

    /// <summary>Aufruf im Baum: Methodenaufrufe werden CallExpression, Delegat-Aufrufe
    /// InvokeExpression.</summary>
    private void EmitTreeInvocation(InvocationExpressionSyntax invocation, CodeBuffer code,
        Action<SourceSpan> recordLine, MethodSymbol lambdaMethode, List<int> paramSlots)
    {
        if (invocation.BoundSymbol is MethodSymbol method && method.Owner.IsDelegateType)
        {
            // Delegat-Aufruf: Ziel ist die Delegat-Expression selbst.
            EmitTreeCallTarget(invocation, method, code, recordLine, lambdaMethode, paramSlots);
            EmitTreeArguments(invocation.Arguments, code, recordLine, lambdaMethode, paramSlots);
            EmitExpressionTypeArg("Invoke", code);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(invocation.BoundType?.FullName ?? "object"));
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(ExpressionCtor("InvokeExpression")));
            return;
        }
        if (invocation.BoundSymbol is MethodSymbol aufruf)
        {
            EmitTreeCallTarget(invocation, aufruf, code, recordLine, lambdaMethode, paramSlots);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(aufruf.Name));
            EmitTreeArguments(invocation.Arguments, code, recordLine, lambdaMethode, paramSlots);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(aufruf.Owner.FullName));
            EmitExpressionTypeArg("Call", code);
            code.Op(HelixOpCode.LdcStr);
            code.U32(AddString(invocation.BoundType?.FullName ?? "object"));
            code.Op(HelixOpCode.NewObj);
            code.U32(AddMethodRef(ExpressionCtor("CallExpression")));
        }
    }

    /// <summary>Argument-Liste als Array von Unter-Bäumen (NewArr + StElem-Tanz).</summary>
    private void EmitTreeArguments(List<ExpressionSyntax> argumente, CodeBuffer code,
        Action<SourceSpan> recordLine, MethodSymbol lambdaMethode, List<int> paramSlots)
    {
        var expressionTyp = _binder.ResolveWrittenName("System.Linq.Expressions.Expression", "", new List<string>())!;
        code.Op(HelixOpCode.LdcI4);
        code.I4(argumente.Count);
        code.Op(HelixOpCode.NewArr);
        code.U32(AddTypeRef(expressionTyp));
        for (int i = 0; i < argumente.Count; i++)
        {
            code.Op(HelixOpCode.Dup);
            code.Op(HelixOpCode.LdcI4);
            code.I4(i);
            EmitTreeExpression(argumente[i], code, recordLine, lambdaMethode, paramSlots);
            code.Op(HelixOpCode.StElem);
        }
    }

    /// <summary>Lädt das this der UMGEBUNG: die this0-Kette der Display-Instanz
    /// (das Closure-Objekt trägt das ursprüngliche this in this0).</summary>
    private void EmitEnvironmentThis(CodeBuffer code, MethodSymbol lambdaMethode)
    {
        EmitClosureConstant(code, lambdaMethode);
        var umgebungTyp = lambdaMethode.Owner.FindField("this0")?.Type.FullName ?? "object";
        code.Op(HelixOpCode.LdcStr);
        code.U32(AddString("this0"));
        EmitExpressionTypeArg("MemberAccess", code);
        code.Op(HelixOpCode.LdcStr);
        code.U32(AddString(umgebungTyp));
        code.Op(HelixOpCode.NewObj);
        code.U32(AddMethodRef(ExpressionCtor("MemberExpression")));
    }

    /// <summary>Constant-Knoten mit der Display-Instanz als Wert (Target für erfasste
    /// Variablen und implizite this-Member — wie das Closure-Objekt in .NET).</summary>
    private void EmitClosureConstant(CodeBuffer code, MethodSymbol lambdaMethode)
    {
        EmitClosureInstance(code);
        EmitExpressionTypeArg("Constant", code);
        code.Op(HelixOpCode.LdcStr);
        code.U32(AddString(lambdaMethode.Owner.FullName));
        code.Op(HelixOpCode.NewObj);
        code.U32(AddMethodRef(ExpressionCtor("ConstantExpression")));
    }

    /// <summary>Binär-Operator als ExpressionType-Argument.</summary>
    private void EmitBinaryTypeArg(BinaryOperatorKind op, CodeBuffer code)
    {
        string name = op switch
        {
            BinaryOperatorKind.Add => "Add",
            BinaryOperatorKind.Sub => "Subtract",
            BinaryOperatorKind.Mul => "Multiply",
            BinaryOperatorKind.Div => "Divide",
            BinaryOperatorKind.Mod => "Modulo",
            BinaryOperatorKind.Eq => "Equal",
            BinaryOperatorKind.Ne => "NotEqual",
            BinaryOperatorKind.Lt => "LessThan",
            BinaryOperatorKind.Gt => "GreaterThan",
            BinaryOperatorKind.Le => "LessThanOrEqual",
            BinaryOperatorKind.Ge => "GreaterThanOrEqual",
            BinaryOperatorKind.AndAnd => "AndAlso",
            BinaryOperatorKind.OrOr => "OrElse",
            BinaryOperatorKind.Shl => "Shl",
            BinaryOperatorKind.Shr => "Shr",
            BinaryOperatorKind.BitAnd => "BitAnd",
            BinaryOperatorKind.BitOr => "BitOr",
            BinaryOperatorKind.BitXor => "BitXor",
            _ => "Add",
        };
        EmitExpressionTypeArg(name, code);
    }
}

