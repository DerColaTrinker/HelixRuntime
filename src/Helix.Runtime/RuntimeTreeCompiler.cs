using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Kompiliert einen Ausdrucksbaum (BCL-Knoten aus System.Linq.Expressions)
/// in HCS-Bytecode — das Laufzeit-Äquivalent zum LambdaCompiler in .NET
/// (der per Reflection.Emit IL erzeugt). Das Ergebnis ist eine synthetische
/// RuntimeMethod ("unser DynamicMethod"), die die VM wie jede andere
/// Methode ausführt — volle VM-Performance nach einmaligem Compile.
///
/// Der generierte Code ist instanzlich: this (LdArg 0) ist die Display-
/// Instanz des Lambda-Kontexts, damit erfasste Variablen (als Felder der
/// Display-Klasse) und this0-Zugriffe direkt funktionieren.
/// </summary>
internal sealed class RuntimeTreeCompiler
{
    private readonly VirtualMachine machine;
    private readonly List<byte> code = new();
    private readonly List<string> strings = new();
    private readonly List<string> typeRefs = new();
    private readonly List<MethodRefEntry> methodRefs = new();
    private readonly List<FieldRefEntry> fieldRefs = new();
    private readonly Dictionary<string, int> stringMap = new();
    private readonly Dictionary<string, int> typeRefMap = new();
    private readonly Dictionary<string, int> methodRefMap = new();
    private readonly Dictionary<string, int> fieldRefMap = new();
    private readonly Dictionary<int, int> labelOffsets = new();
    private readonly List<(int Position, int Label)> pending = new();
    private int nextLabel;

    private HelixInstance baum = null!;
    private List<HelixInstance> parameter = null!;
    private readonly Dictionary<string, int> nodeTypeWerte = new();

    /// <summary>
    /// Liest einen ExpressionType-Wert aus der BCL-Enumeration (keine
    /// Sync-Annahme mit den Zahlen im Compiler — die Werte kommen aus dem
    /// Archiv, wie beim Emitter auch).
    /// </summary>
    private int NodeTypeWert(string name)
    {
        if (!nodeTypeWerte.TryGetValue(name, out var wert))
        {
            var typ = machine.Archives.FindType("System.Linq.Expressions.ExpressionType")
                ?? throw new HelixRuntimeException("Compile(): ExpressionType-Enumeration nicht gefunden.");
            var feld = typ.Fields.FirstOrDefault(f => f.Name == name)
                ?? throw new HelixRuntimeException($"Compile(): ExpressionType.{name} fehlt.");
            wert = (int)feld.Constant!;
            nodeTypeWerte[name] = wert;
        }
        return wert;
    }

    public RuntimeTreeCompiler(VirtualMachine machine)
    {
        this.machine = machine;
    }

    /// <summary>
    /// Kompiliert den Baum in eine synthetische Methode. Die Rückgabe ist
    /// der Aufruf-Delegat (Target: die Display-Instanz des Lambda-Kontexts).
    /// </summary>
    public HelixDelegate Kompilieren(HelixInstance baum)
    {
        this.baum = baum;

        // Delegattyp aus dem TypeName der Wurzel lesen (.invoke-Signatur).
        string delegatName = StringFeld(baum, "typeName");
        var delegatTyp = machine.Archives.FindType(delegatName)
            ?? throw new HelixRuntimeException($"Compile(): Der Delegattyp '{delegatName}' wurde nicht gefunden.");
        var invoke = delegatTyp.Methods.FirstOrDefault(m => m.Name == ".invoke")
            ?? throw new HelixRuntimeException($"Compile(): '{delegatName}' hat keine invoke-Signatur.");

        // Parameter-Knoten (identitätsstabil) einsammeln.
        parameter = new List<HelixInstance>();
        var parameterArray = Feld(baum, "parameters") as HelixArray
            ?? throw new HelixRuntimeException("Compile(): Der Baum hat kein Parameter-Array.");
        foreach (var element in parameterArray.Data)
        {
            parameter.Add((HelixInstance)element!);
        }

        // Körper kompilieren.
        var body = (HelixInstance)Feld(baum, "body")!;
        Emit(body);

        Op(HelixOpCode.Ret);

        // Labels auflösen.
        foreach (var (position, label) in pending)
        {
            var ziel = labelOffsets[label];
            code[position] = (byte)ziel;
            code[position + 1] = (byte)(ziel >> 8);
            code[position + 2] = (byte)(ziel >> 16);
            code[position + 3] = (byte)(ziel >> 24);
        }

        // Die Display-Instanz: erste Constant mit einer __Closure_-Instanz.
        // Bäume ohne erfasste Variablen haben keine — das Target ist dann null
        // (der generierte Code nutzt this nicht).
        var display = FindeDisplayInstanz(baum);

        // Die synthetische Methode + Typ mit den gefüllten Tabellen.
        var typ = machine.Archives.EnsureSyntheticType("System.Linq.Expressions.CompiledTree");
        typ.Strings = strings.ToArray();
        typ.TypeRefs = typeRefs.ToArray();
        typ.MethodRefTable = methodRefs;
        typ.FieldRefTable = fieldRefs;

        var methode = new RuntimeMethod(
            "Invoke", invoke.ReturnTypeRef, invoke.ParamTypeRefs, MemberFlags.Public,
            typ, localCount: 0, maxStack: 256, code: code.ToArray(),
            exceptions: new List<ExceptionTableEntry>(), lines: new List<DebugLineEntry>(),
            localNames: new List<LocalNameEntry>(), sourceFiles: new List<string>());

        return new HelixDelegate(display, methode);
    }

    // ------------------------------------------------------------------
    // Tabellen
    // ------------------------------------------------------------------

    private int StringIndex(string wert)
    {
        if (!stringMap.TryGetValue(wert, out var index))
        {
            index = strings.Count;
            strings.Add(wert);
            stringMap[wert] = index;
        }
        return index;
    }

    private int TypeRefIndex(string name)
    {
        if (!typeRefMap.TryGetValue(name, out var index))
        {
            index = typeRefs.Count;
            typeRefs.Add(name);
            typeRefMap[name] = index;
        }
        return index;
    }

    private int MethodRefIndex(string klassenName, string methodeName, string[] paramTypNamen)
    {
        string key = klassenName + "::" + methodeName + "/" + string.Join(",", paramTypNamen);
        if (!methodRefMap.TryGetValue(key, out var index))
        {
            index = methodRefs.Count;
            methodRefs.Add(new MethodRefEntry
            {
                TypeRefIndex = TypeRefIndex(klassenName),
                Name = methodeName,
                ParamTypeRefIndices = paramTypNamen.Select(TypeRefIndex).ToArray(),
            });
            methodRefMap[key] = index;
        }
        return index;
    }

    private int FieldRefIndex(string klassenName, string feldName)
    {
        string key = klassenName + "::" + feldName;
        if (!fieldRefMap.TryGetValue(key, out var index))
        {
            index = fieldRefs.Count;
            fieldRefs.Add(new FieldRefEntry { TypeRefIndex = TypeRefIndex(klassenName), Name = feldName });
            fieldRefMap[key] = index;
        }
        return index;
    }

    // ------------------------------------------------------------------
    // Code-Emission
    // ------------------------------------------------------------------

    private void Op(HelixOpCode op) => code.Add((byte)op);

    private void U16(int wert)
    {
        code.Add((byte)wert);
        code.Add((byte)(wert >> 8));
    }

    private void U32(int wert)
    {
        code.Add((byte)wert);
        code.Add((byte)(wert >> 8));
        code.Add((byte)(wert >> 16));
        code.Add((byte)(wert >> 24));
    }

    private void I8(long wert) => U32((int)wert);

    private void R8(double wert) => I8(BitConverter.DoubleToInt64Bits(wert));

    private int NeueMarke() => nextLabel++;

    private void Marke(int label) => labelOffsets[label] = code.Count;

    private void Sprung(HelixOpCode op, int label)
    {
        Op(op);
        pending.Add((code.Count, label));
        U32(0);
    }

    /// <summary>Emitiert ein char/long/double-Literal in der Form, die die VM erwartet.</summary>
    private void EmitWertLiteral(object? wert)
    {
        switch (wert)
        {
            case bool b:
                Op(b ? HelixOpCode.LdcTrue : HelixOpCode.LdcFalse);
                break;
            case int i:
                Op(HelixOpCode.LdcI4);
                U32(i);
                break;
            case long l:
                Op(HelixOpCode.LdcI8);
                I8(l);
                break;
            case byte b:
                Op(HelixOpCode.LdcI4);
                U32(b);
                break;
            case double d:
                Op(HelixOpCode.LdcR8);
                R8(d);
                break;
            case char c:
                Op(HelixOpCode.LdcChar);
                U16(c);
                break;
            case string s:
                Op(HelixOpCode.LdcStr);
                U32(StringIndex(s));
                break;
            case null:
                Op(HelixOpCode.LdcNull);
                break;
            case HelixInstance instanz when instanz.Type.FullName.Contains("__Closure_"):
                // Die Display-Instanz: this des generierten Codes.
                Op(HelixOpCode.LdArg);
                U16(0);
                break;
            default:
                throw new HelixRuntimeException(
                    $"Compile(): Constant vom Typ '{wert?.GetType().Name}' kann nicht in Bytecode übersetzt werden.");
        }
    }

    // ------------------------------------------------------------------
    // Baum-Walk
    // ------------------------------------------------------------------

    private void Emit(HelixInstance knoten)
    {
        int nodeType = (int)Feld(knoten, "nodeType")!;
        string typeName = StringFeld(knoten, "typeName");

        if (nodeType == NodeTypeWert("Lambda"))
        {
            throw new HelixRuntimeException(
                "Compile(): Verschachtelte Lambda-Bäume werden in dieser Version nicht unterstützt.");
        }

        if (nodeType == NodeTypeWert("Parameter"))
        {
            // Identitäts-Suche: welchen Index hat dieser Parameter-Knoten?
            int index = parameter.FindIndex(p => ReferenceEquals(p, knoten));
            if (index < 0)
            {
                throw new HelixRuntimeException("Compile(): Parameter-Knoten ohne Zuordnung.");
            }
            Op(HelixOpCode.LdArg);
            U16(index + 1); // this = Slot 0
            return;
        }

        if (nodeType == NodeTypeWert("Constant"))
        {
            EmitWertLiteral(Feld(knoten, "value"));
            return;
        }

        if (nodeType == NodeTypeWert("MemberAccess"))
        {
            var ziel = Feld(knoten, "target") as HelixInstance;
            string memberName = StringFeld(knoten, "memberName");
            if (ziel != null)
            {
                Emit(ziel);
            }
            else
            {
                // Statisches Member: Null-Platzhalter.
                Op(HelixOpCode.LdcNull);
            }
            string zielKlasse = StringFeld(ziel!, "typeName");
            Op(HelixOpCode.LdFld);
            U32(FieldRefIndex(zielKlasse, memberName));
            return;
        }

        if (nodeType == NodeTypeWert("Call"))
        {
            var ziel = Feld(knoten, "target") as HelixInstance;
            string methodeName = StringFeld(knoten, "methodName");
            string deklarierendeKlasse = StringFeld(knoten, "DeclaringTypeName");
            var argumente = KnotenArray(knoten, "Arguments");

            if (ziel != null)
            {
                Emit(ziel);
            }
            foreach (var argument in argumente)
            {
                Emit(argument);
            }
            var paramNamen = argumente.Select(a => StringFeld(a, "typeName")).ToArray();
            int methodRef = MethodRefIndex(deklarierendeKlasse, methodeName, paramNamen);
            Op(ziel != null ? HelixOpCode.CallVirt : HelixOpCode.Call);
            U32(methodRef);
            return;
        }

        if (nodeType == NodeTypeWert("Invoke"))
        {
            var ziel = (HelixInstance)Feld(knoten, "target")!;
            var argumente = KnotenArray(knoten, "Arguments");
            foreach (var argument in argumente)
            {
                Emit(argument);
            }
            Emit(ziel);
            Op(HelixOpCode.CallDelegate);
            return;
        }

        if (nodeType == NodeTypeWert("Index"))
        {
            var objekt = (HelixInstance)Feld(knoten, "objekt")!;
            var argumente = KnotenArray(knoten, "Arguments");
            Emit(objekt);
            foreach (var argument in argumente)
            {
                Emit(argument);
            }
            string objektKlasse = StringFeld(objekt, "typeName");
            var paramNamen = argumente.Select(a => StringFeld(a, "typeName")).ToArray();
            int methodRef = MethodRefIndex(objektKlasse, "get_Item", paramNamen);
            Op(HelixOpCode.CallVirt);
            U32(methodRef);
            return;
        }

        if (nodeType == NodeTypeWert("New"))
        {
            var argumente = KnotenArray(knoten, "Arguments");
            foreach (var argument in argumente)
            {
                Emit(argument);
            }
            var paramNamen = argumente.Select(a => StringFeld(a, "typeName")).ToArray();
            int methodRef = MethodRefIndex(typeName, ".ctor", paramNamen);
            Op(HelixOpCode.NewObj);
            U32(methodRef);
            return;
        }

        if (nodeType == NodeTypeWert("NewArray"))
        {
            string elementTyp = StringFeld(knoten, "elementTypeName");
            var size = Feld(knoten, "size") as HelixInstance;
            var initializers = Feld(knoten, "initializers") as HelixArray;
            if (size != null)
            {
                Emit(size);
                Op(HelixOpCode.NewArr);
                U32(TypeRefIndex(elementTyp));
            }
            else
            {
                Op(HelixOpCode.LdcI4);
                U32(initializers!.Data.Length);
                Op(HelixOpCode.NewArr);
                U32(TypeRefIndex(elementTyp));
                for (int i = 0; i < initializers.Data.Length; i++)
                {
                    Op(HelixOpCode.Dup);
                    Op(HelixOpCode.LdcI4);
                    U32(i);
                    Emit((HelixInstance)initializers.Data[i]!);
                    Op(HelixOpCode.StElem);
                }
            }
            return;
        }

        if (nodeType == NodeTypeWert("TypeIs"))
        {
            var operand = (HelixInstance)Feld(knoten, "operand")!;
            string checkTypeName = StringFeld(knoten, "checkTypeName");
            Emit(operand);
            Op(HelixOpCode.IsInst);
            U32(TypeRefIndex(checkTypeName));
            return;
        }

        if (nodeType == NodeTypeWert("Conditional"))
        {
            var test = (HelixInstance)Feld(knoten, "condition")!;
            var ifTrue = (HelixInstance)Feld(knoten, "ifTrue")!;
            var ifFalse = (HelixInstance)Feld(knoten, "ifFalse")!;
            Emit(test);
            int elseMarke = NeueMarke();
            int endMarke = NeueMarke();
            Sprung(HelixOpCode.BrFalse, elseMarke);
            Emit(ifTrue);
            Sprung(HelixOpCode.Br, endMarke);
            Marke(elseMarke);
            Emit(ifFalse);
            Marke(endMarke);
            return;
        }

        if (nodeType == NodeTypeWert("Not") || nodeType == NodeTypeWert("Negate")
            || nodeType == NodeTypeWert("Convert"))
        {
            var operand = (HelixInstance)Feld(knoten, "operand")!;
            Emit(operand);
            if (nodeType == NodeTypeWert("Not"))
            {
                // bool-Negation über Sprung-Tanz (die VM-Not ist bitweise).
                int trueMarke = NeueMarke();
                int endMarke = NeueMarke();
                Sprung(HelixOpCode.BrTrue, trueMarke);
                Op(HelixOpCode.LdcTrue);
                Sprung(HelixOpCode.Br, endMarke);
                Marke(trueMarke);
                Op(HelixOpCode.LdcFalse);
                Marke(endMarke);
            }
            else if (nodeType == NodeTypeWert("Negate"))
            {
                Op(HelixOpCode.Neg);
            }
            else
            {
                Op(HelixOpCode.CastClass);
                U32(TypeRefIndex(typeName));
            }
            return;
        }

        if (nodeType == NodeTypeWert("AndAlso") || nodeType == NodeTypeWert("OrElse"))
        {
            var left = (HelixInstance)Feld(knoten, "left")!;
            var right = (HelixInstance)Feld(knoten, "right")!;
            int endMarke = NeueMarke();
            Emit(left);
            Op(HelixOpCode.Dup);
            Sprung(nodeType == NodeTypeWert("AndAlso") ? HelixOpCode.BrFalse : HelixOpCode.BrTrue, endMarke);
            Op(HelixOpCode.Pop);
            Emit(right);
            Marke(endMarke);
            return;
        }

        // Binäre Operatoren.
        var links = (HelixInstance)Feld(knoten, "left")!;
        var rechts = (HelixInstance)Feld(knoten, "right")!;
        Emit(links);
        Emit(rechts);
        Op(BinaryOp(nodeType));
    }

    /// <summary>
    /// Binär-Knoten -> Opcode. Die Zahlen sind die Positionen der
    /// ExpressionType-Enumeration in der BCL (bcl/System/Linq/Expressions/
    /// ExpressionType.hx) — bei Änderungen dort hier mitziehen.
    /// </summary>
    private static HelixOpCode BinaryOp(int nodeType) => nodeType switch
    {
        5 => HelixOpCode.Add,        // Add
        6 => HelixOpCode.Sub,        // Subtract
        7 => HelixOpCode.Mul,        // Multiply
        8 => HelixOpCode.Div,        // Divide
        9 => HelixOpCode.Mod,        // Modulo
        15 => HelixOpCode.Eq,        // Equal
        16 => HelixOpCode.Ne,        // NotEqual
        19 => HelixOpCode.Lt,        // LessThan
        17 => HelixOpCode.Gt,        // GreaterThan
        20 => HelixOpCode.Le,        // LessThanOrEqual
        18 => HelixOpCode.Ge,        // GreaterThanOrEqual
        10 => HelixOpCode.Shl,       // Shl
        11 => HelixOpCode.Shr,       // Shr
        12 => HelixOpCode.And,       // BitAnd
        13 => HelixOpCode.Or,        // BitOr
        14 => HelixOpCode.Xor,       // BitXor
        _ => throw new HelixRuntimeException($"Compile(): Unbekannter Binär-Knoten {nodeType}."),
    };

    private HelixInstance[] KnotenArray(HelixInstance knoten, string feldName)
    {
        var array = Feld(knoten, feldName) as HelixArray
            ?? throw new HelixRuntimeException($"Compile(): '{feldName}' ist kein Array.");
        return array.Data.Select(e => (HelixInstance)e!).ToArray();
    }

    /// <summary>Die Display-Instanz: erste Constant mit einer __Closure_-Instanz als Wert.</summary>
    private HelixInstance? FindeDisplayInstanz(HelixInstance knoten)
    {
        if (nodeTypeWerte.TryGetValue("Constant", out var constantWert) == false)
        {
            constantWert = NodeTypeWert("Constant");
        }
        if ((int)Feld(knoten, "nodeType")! == constantWert)
        {
            if (Feld(knoten, "value") is HelixInstance instanz && instanz.Type.FullName.Contains("__Closure_"))
            {
                return instanz;
            }
            return null;
        }
        // Über die GESAMTE Vererbungskette iterieren (die Knoten-Felder
        // liegen auf den Basisklassen: parameters/body auf LambdaExpression,
        // nodeType/value auf Expression).
        for (var t = knoten.Type; t != null; t = t.Base)
        foreach (var feld in t.Fields)
        {
            var wert = knoten.Fields[feld.Slot];
            if (wert is HelixInstance unterknoten && IstExpressionKnoten(unterknoten))
            {
                var gefunden = FindeDisplayInstanz(unterknoten);
                if (gefunden != null) return gefunden;
            }
            else if (wert is HelixArray array)
            {
                foreach (var element in array.Data)
                {
                    if (element is HelixInstance knotenInstanz && IstExpressionKnoten(knotenInstanz))
                    {
                        var gefunden = FindeDisplayInstanz(knotenInstanz);
                        if (gefunden != null) return gefunden;
                    }
                }
            }
        }
        return null;
    }

    /// <summary>true, wenn die Instanz ein Expression-Knoten ist (die Basis-Klasse
    /// Expression trägt das nodeType-Feld — über die Vererbungskette gesucht).</summary>
    private static bool IstExpressionKnoten(HelixInstance instanz)
    {
        for (var t = instanz.Type; t != null; t = t.Base)
        {
            if (t.Fields.Any(f => f.Name == "nodeType")) return true;
        }
        return false;
    }

    /// <summary>Liest ein Feld einer Knoten-Instanz per Name (über die Vererbungskette).</summary>
    private static object? Feld(HelixInstance instanz, string name)
    {
        for (var t = instanz.Type; t != null; t = t.Base)
        {
            foreach (var f in t.Fields)
            {
                if (f.Name == name) return instanz.Fields[f.Slot];
            }
        }
        throw new HelixRuntimeException($"Compile(): Feld '{name}' fehlt auf {instanz.Type.FullName}.");
    }

    private static string StringFeld(HelixInstance instanz, string name)
    {
        return Feld(instanz, name) as string
            ?? throw new HelixRuntimeException($"Compile(): Feld '{name}' ist kein String.");
    }
}
