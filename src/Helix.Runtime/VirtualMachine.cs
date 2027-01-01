using System.Globalization;
using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Die virtuelle Maschine: interpretiert den Helix-Bytecode.
///
/// Architektur-Überblick:
///  - Jede Methodenausführung bekommt einen <see cref="Frame"/> (Locals,
///    Auswertungsstapel, Programmzähler). Die Helix-Aufrufkette liegt als
///    explizite Frame-Liste vor – das ist zugleich die Wurzelmenge des GC.
///  - Werte sind .NET-Objekte: int, bool, string sind .NET-Primitive,
///    Helix-Klassen sind <see cref="HelixInstance"/>, Arrays <see cref="HelixArray"/>.
///  - Ausnahmen: Der Throw-Opcode erzeugt ein <see cref="HelixThrowSignal"/>,
///    das durch die Frames nach oben wandert, bis eine catch-Klausel der
///    Ausnahmetabellen passt.
///  - GC: Der Heap sammelt Mark-and-Sweep; Roots sind Frames, statische
///    Felder und die Temp-Roots der VM.
/// </summary>
public sealed class VirtualMachine
{
    public const int MaxCallDepth = 2000;

    public ArchiveSet Archives { get; }

    /// <summary>Die Builder für zur Laufzeit erzeugte Methoden (System.Reflection.Emit).</summary>
    internal readonly List<RuntimeMethodBuilder> MethodBuilders = new();
    public Heap Heap { get; } = new();
    public IntrinsicRegistry Intrinsics { get; } = new();

    /// <summary>Ausgabe der Konsole-Intrinsics (in Tests umleitbar).</summary>
    public TextWriter Out { get; set; } = Console.Out;

    /// <summary>Fehlerausgabe (Stack Traces unbehandelter Ausnahmen).</summary>
    public TextWriter Error { get; set; } = Console.Error;

    /// <summary>Eingabe für Console.ReadLine.</summary>
    public TextReader In { get; set; } = Console.In;

    /// <summary>Debugger-Controller (null = normale Ausführung).</summary>
    public DebugController? Debug { get; set; }

    // Die Helix-Aufrufkette (wichtig für GC-Roots, Debugger und Traces):
    private readonly List<Frame> _frames = new();

    // Temporäre GC-Roots für Werte außerhalb von Frames (z. B. String-Verkettung):
    private readonly List<object?> _tempRoots = new();

    public VirtualMachine(ArchiveSet archives)
    {
        Archives = archives;
        Heap.SetRootsProvider(GetGcRoots);
        BuiltinIntrinsics.RegisterAll(Intrinsics, this);
    }

    // ==================================================================
    // Programmausführung
    // ==================================================================

    /// <summary>
    /// Findet den Einstiegspunkt und führt das Programm aus.
    /// Der Rückgabewert von Main (int) wird zum Exit-Code; eine unbehandelte
    /// Ausnahme erzeugt Exit-Code 1 und einen Stack Trace auf der Fehlerausgabe.
    /// </summary>
    public ExecutionResult RunProgram(ArchiveReader app, string[] args)
    {
        try
        {
            var entry = FindEntryPoint(Archives, app);
            if (entry is null)
            {
                Error.WriteLine("Kein Einstiegspunkt gefunden (statische Main-Methode fehlt).");
                return new ExecutionResult { ExitCode = 1, UncaughtException = true };
            }

            // Argumente als string[]-Array für Main aufbereiten.
            var argsArray = Heap.AllocateArray("string", args.Length);
            for (int i = 0; i < args.Length; i++) argsArray.Data[i] = args[i];
            _tempRoots.Add(argsArray);

            object? result = ExecuteMethod(entry, entry.ParamTypeRefs.Length == 0
                ? Array.Empty<object?>()
                : new object?[] { argsArray });

            _tempRoots.RemoveAt(_tempRoots.Count - 1);

            int exitCode = result is int code ? code : 0;
            return new ExecutionResult { ExitCode = exitCode };
        }
        catch (ProcessExitSignal exit)
        {
            return new ExecutionResult { ExitCode = exit.Code };
        }
        catch (HelixThrowSignal signal)
        {
            string summary = ToDisplayString(signal.Exception);
            Error.WriteLine("Unbehandelte Ausnahme: " + summary);
            foreach (var entry in signal.Trace)
            {
                Error.WriteLine(entry.Format());
            }
            return new ExecutionResult
            {
                ExitCode = 1,
                UncaughtException = true,
                ExceptionSummary = summary,
            };
        }
        catch (HelixRuntimeException ex)
        {
            Error.WriteLine("Laufzeitfehler: " + ex.Message);
            return new ExecutionResult { ExitCode = 1, UncaughtException = true };
        }
    }

    /// <summary>Sucht die statische Main-Methode (Manifest-Angabe oder Suche).</summary>
    public static RuntimeMethod? FindEntryPoint(ArchiveSet archives, ArchiveReader app)
    {
        string? entryRef = app.Manifest.EntryPoint;
        if (entryRef != null)
        {
            int sep = entryRef.IndexOf("::", StringComparison.Ordinal);
            if (sep > 0)
            {
                string typeName = entryRef[..sep];
                string methodName = entryRef[(sep + 2)..];
                var type = archives.FindType(typeName);
                // Exakte Signatur zuerst; daneben zählt jede statische Methode
                // dieses Namens (Main darf 0 Parameter oder string[] haben).
                return type?.FindMethod(methodName, Array.Empty<string>())
                       ?? type?.Methods.FirstOrDefault(m => m.Name == methodName && m.IsStatic);
            }
        }

        // Suche in allen Archiven nach einer statischen Main-Methode.
        foreach (var archive in archives.Archives)
        {
            foreach (string typeName in archive.TypeNames)
            {
                var type = archives.FindType(typeName);
                var method = type?.Methods.FirstOrDefault(m =>
                    m.Name == "Main" && m.IsStatic && m.Code != null);
                if (method != null) return method;
            }
        }
        return null;
    }

    // ==================================================================
    // Methodenausführung
    // ==================================================================

    /// <summary>
    /// Führt eine Methode aus (rekursiv für Aufrufe). Die Ausnahmebehandlung:
    /// Wirft eine Methode, versucht DIESER Frame zu fangen; klappt das nicht,
    /// wandert das Signal zum Aufrufer.
    /// </summary>
    public object? ExecuteMethod(RuntimeMethod method, object?[] argsIncludingThis)
    {
        var frame = RentFrame(method, argsIncludingThis);
        try
        {
            return RunFrame(frame);
        }
        finally
        {
            ReturnFrame(frame);
        }
    }

    // ---- Frame-Pool ---------------------------------------------------------
    // Methodenaufrufe allozieren sonst bei jedem Aufruf zwei Arrays (Locals
    // + Stapel) — der dominierende Kostenfaktor heißer Pfade (LINQ-Prädikate,
    // Sortiervergleiche, Rekursion). Der Pool gibt die Frames LIFO zurück:
    // Der zuletzt beendete Frame passt meist für den nächsten Aufruf. Die
    // Arrays werden beim Zurückgeben GELEERT (keine alten Referenzen — der
    // GC sieht nur leere Arrays, kein Leck) und bei Bedarf vergrößert.
    // Generator-Frames (yield) nehmen NICHT am Pool teil (sie werden
    // geparkt und leben weiter).

    private readonly Stack<Frame> _framePool = new();
    private const int FramePoolLimit = 128;

    private Frame RentFrame(RuntimeMethod method, object?[] argsIncludingThis)
    {
        if (_framePool.Count > 0)
        {
            var frame = _framePool.Pop();
            frame.Recycle(method, argsIncludingThis);
            return frame;
        }
        return new Frame(method, argsIncludingThis);
    }

    private void ReturnFrame(Frame frame)
    {
        if (_framePool.Count < FramePoolLimit)
        {
            _framePool.Push(frame);
        }
    }

    /// <summary>
    /// Führt einen Frame bis zur Rückkehr aus — oder bis zu einem yield:
    /// dann wird der Frame eingefroren (GeneratorSuspended) und kann per
    /// ResumeGenerator an derselben Stelle fortgesetzt werden.
    /// </summary>
    private object? RunFrame(Frame frame)
    {
        if (_frames.Count >= MaxCallDepth)
        {
            throw new HelixRuntimeException(
                "Stapelüberlauf: Die maximale Aufruftiefe (" + MaxCallDepth + ") wurde überschritten.");
        }

        _frames.Add(frame);
        try
        {
            // Schleife statt Rückkehr aus dem catch: Der fortgesetzte RunLoop
            // bleibt so weiterhin durch DIESEN Frame-Handler geschützt (mehrere
            // try/catch-Blöcke nacheinander in einer Methode funktionieren).
            while (true)
            {
                HelixThrowSignal signal;
                try
                {
                    return RunLoop(frame);
                }
                catch (HelixThrowSignal geworfen)
                {
                    signal = geworfen;
                }
                catch (IntrinsicThrowSignal intrinsic)
                {
                    // HCS-Ausnahme aus einem Intrinsic, das über Call/CallVirt
                    // (Brückenklasse) erreicht wurde: in ein echtes Signal
                    // umwandeln und im SELBEN Durchlauf durch die Handler-
                    // Suche schicken. Ein Wurf aus dem catch heraus würde
                    // diesen Frame überspringen und direkt beim Aufrufer
                    // landen — der catch der aktuellen Methode würde nie
                    // gefragt (Intrinsic-Ausnahmen wären nie fangbar).
                    signal = BuildThrowSignal(intrinsic.Exception, frame);
                }

                var handler = FindHandler(frame, signal);
                if (handler == null)
                {
                    throw signal; // dieser Frame fängt nicht – Signal wandert zum Aufrufer
                }
                frame.Sp = handler.HandlerStackDepth;
                frame.Push(signal.Exception);
                frame.Pc = handler.HandlerStart;
                // Schleifenkopf: Ausführung ab dem Handler fortsetzen.
            }
        }
        finally
        {
            _frames.RemoveAt(_frames.Count - 1);
        }
    }

    /// <summary>Findet den passenden catch-Handler (kleinster umschließender Bereich gewinnt).</summary>
    private ExceptionTableEntry? FindHandler(Frame frame, HelixThrowSignal signal)
    {
        int offset = ReferenceEquals(frame, signal.OriginFrame) ? signal.OriginOffset : frame.LastInstrStart;
        ExceptionTableEntry? best = null;
        foreach (var entry in frame.Method.Exceptions)
        {
            if (offset < entry.TryStart || offset >= entry.TryEnd) continue;
            if (entry.CatchTypeRefIndex >= 0)
            {
                var catchType = frame.Method.DeclaringType.ResolveTypeRef(Archives, entry.CatchTypeRefIndex);
                if (catchType is null || !catchType.IsAssignableFrom(signal.Exception.Type)) continue;
            }
            if (best == null ||
                (entry.TryEnd - entry.TryStart) < (best.TryEnd - best.TryStart))
            {
                best = entry;
            }
        }
        return best;
    }

    // ==================================================================
    // Der Interpreter-Loop
    // ==================================================================

    private object? RunLoop(Frame frame)
    {
        var code = frame.Method.Code!;
        var declaringType = frame.Method.DeclaringType;

        while (true)
        {
            frame.LastInstrStart = frame.Pc;
            var op = (HelixOpCode)code[frame.Pc++];

            if (Debug != null && Debug.CheckStop(this, frame, op))
            {
                // Der Debugger hat angehalten und die Steuerung übernommen;
                // nach der Rückkehr läuft die Ausführung normal weiter.
            }

            switch (op)
            {
                // ---- Stapel ----
                case HelixOpCode.Nop:
                    break;
                case HelixOpCode.Pop:
                    frame.Sp--;
                    break;
                case HelixOpCode.Dup:
                    frame.Push(frame.Stack[frame.Sp - 1]);
                    break;
                case HelixOpCode.Dup2:
                    // Oberste zwei Werte duplizieren: [a, b] -> [a, b, a, b]
                    frame.Push(frame.Stack[frame.Sp - 2]);
                    frame.Push(frame.Stack[frame.Sp - 2]);
                    break;

                // ---- Konstanten ----
                case HelixOpCode.LdcI4:
                    frame.Push(ReadI4(frame));
                    break;
                case HelixOpCode.LdcR8:
                    frame.Push(ReadR8(frame));
                    break;
                case HelixOpCode.LdcChar:
                    frame.Push((char)ReadU16(frame));
                    break;
                case HelixOpCode.LdcI8:
                    frame.Push(ReadI8(frame));
                    break;
                case HelixOpCode.LdcStr:
                    frame.Push(declaringType.Strings[ReadU32(frame)]);
                    break;
                case HelixOpCode.LdcNull:
                    frame.Push(null);
                    break;
                case HelixOpCode.LdcTrue:
                    frame.Push(true);
                    break;
                case HelixOpCode.LdcFalse:
                    frame.Push(false);
                    break;

                // ---- Lokale/Argumente ----
                case HelixOpCode.LdLoc:
                case HelixOpCode.LdArg:
                    {
                        int slot = ReadU16(frame);
                        if (slot >= frame.Locals.Length)
                            throw new HelixRuntimeException(
                                $"Ungültiger Slot {slot} in {declaringType.FullName}::{frame.Method.Name} (Lokale: {frame.Locals.Length}).");
                        frame.Push(frame.Locals[slot]);
                        break;
                    }
                case HelixOpCode.StLoc:
                case HelixOpCode.StArg:
                    {
                        int slot = ReadU16(frame);
                        if (slot >= frame.Locals.Length)
                            throw new HelixRuntimeException(
                                $"Ungültiger Slot {slot} in {declaringType.FullName}::{frame.Method.Name} (Lokale: {frame.Locals.Length}).");
                        frame.Locals[slot] = frame.Pop();
                        break;
                    }

                // ---- Arithmetik ----
                case HelixOpCode.Add:
                    {
                        object? r = frame.Pop(), l = frame.Pop();
                        if (l is string || r is string)
                        {
                            frame.Push(ValueToStringForConcat(l) + ValueToStringForConcat(r));
                        }
                        else if (IsFloating(l) || IsFloating(r))
                        {
                            frame.Push(AsDouble(l) + AsDouble(r));
                        }
                        else if (l is long || r is long)
                        {
                            frame.Push(unchecked(AsLong(l) + AsLong(r)));
                        }
                        else if (IsIntegral(l) && IsIntegral(r))
                        {
                            frame.Push(unchecked(AsInt(l) + AsInt(r)));
                        }
                        else
                        {
                            ThrowRuntime(frame, "System.InvalidOperationException",
                                $"Der Operator '+' ist für diese Werte nicht definiert.");
                        }
                        break;
                    }
                case HelixOpCode.Sub:
                case HelixOpCode.Mul:
                case HelixOpCode.Div:
                case HelixOpCode.Mod:
                    {
                        if (IsFloating(frame.Stack[frame.Sp - 1]) || IsFloating(frame.Stack[frame.Sp - 2]))
                        {
                            double r = AsDouble(frame.Pop()), l = AsDouble(frame.Pop());
                            frame.Push(op switch
                            {
                                HelixOpCode.Sub => l - r,
                                HelixOpCode.Mul => l * r,
                                HelixOpCode.Div => l / r,   // IEEE: x/0 -> Unendlich, kein Fehler
                                _ => l % r,
                            });
                        }
                        else if (frame.Stack[frame.Sp - 1] is long || frame.Stack[frame.Sp - 2] is long)
                        {
                            // Long-Arithmetik (ein Operand long -> beide promoted).
                            long r = AsLong(frame.Pop()), l = AsLong(frame.Pop());
                            frame.Push(op switch
                            {
                                HelixOpCode.Sub => unchecked(l - r),
                                HelixOpCode.Mul => unchecked(l * r),
                                HelixOpCode.Div => l == long.MinValue && r == -1 ? l : (r == 0 ? ThrowDivideByZero(frame) : l / r),
                                _ => r == 0 ? ThrowDivideByZero(frame) : l % r,
                            });
                        }
                        else
                        {
                            int r = RequireInt(frame, frame.Pop(), op);
                            int l = RequireInt(frame, frame.Pop(), op);
                            frame.Push(op switch
                            {
                                HelixOpCode.Sub => unchecked(l - r),
                                HelixOpCode.Mul => unchecked(l * r),
                                HelixOpCode.Div => l == int.MinValue && r == -1 ? l : (r == 0 ? ThrowDivideByZero(frame) : l / r),
                                _ => r == 0 ? ThrowDivideByZero(frame) : l % r,
                            });
                        }
                        break;
                    }
                case HelixOpCode.Neg:
                    {
                        object? v = frame.Pop();
                        if (v is double d) frame.Push(-d);
                        else if (v is long lv) frame.Push(-lv);
                        else frame.Push(-RequireInt(frame, v, op)); // char promoted zu int
                        break;
                    }

                // ---- Bitweise Operationen ----
                case HelixOpCode.And:
                case HelixOpCode.Or:
                case HelixOpCode.Xor:
                    {
                        object? r = frame.Pop(), l = frame.Pop();
                        if (l is long || r is long)
                        {
                            // Promotion zu long (wie bei der Arithmetik).
                            long a = AsLong(l), b = AsLong(r);
                            frame.Push(op switch
                            {
                                HelixOpCode.And => a & b,
                                HelixOpCode.Or => a | b,
                                _ => a ^ b,
                            });
                        }
                        else
                        {
                            int a = RequireInt(frame, l, op), b = RequireInt(frame, r, op);
                            frame.Push(op switch
                            {
                                HelixOpCode.And => a & b,
                                HelixOpCode.Or => a | b,
                                _ => a ^ b,
                            });
                        }
                        break;
                    }
                case HelixOpCode.Not:
                    {
                        // ~x: alle Bits umdrehen (=-x-1). long bleibt long.
                        object? v = frame.Pop();
                        if (v is long lv) frame.Push(~lv);
                        else frame.Push(~RequireInt(frame, v, op));
                        break;
                    }
                case HelixOpCode.Shl:
                case HelixOpCode.Shr:
                    {
                        // Breite vom Stapel; C# maskiert: int & 31, long & 63.
                        // ">>" ist signenerhaltend (arithmetische Verschiebung).
                        int width = RequireInt(frame, frame.Pop(), op);
                        object? l = frame.Pop();
                        if (l is long lv)
                        {
                            long count = width & 63;
                            frame.Push(op == HelixOpCode.Shl ? lv << (int)count : lv >> (int)count);
                        }
                        else
                        {
                            int a = RequireInt(frame, l, op);
                            int count = width & 31;
                            frame.Push(op == HelixOpCode.Shl ? a << count : a >> count);
                        }
                        break;
                    }

                // ---- Vergleiche ----
                case HelixOpCode.Eq:
                    {
                        object? r = frame.Pop(), l = frame.Pop();
                        frame.Push(ValuesEqual(l, r));
                        break;
                    }
                case HelixOpCode.Ne:
                    {
                        object? r = frame.Pop(), l = frame.Pop();
                        frame.Push(!ValuesEqual(l, r));
                        break;
                    }
                case HelixOpCode.Lt:
                case HelixOpCode.Gt:
                case HelixOpCode.Le:
                case HelixOpCode.Ge:
                    {
                        double r = AsDouble(frame.Pop());
                        double l = AsDouble(frame.Pop());
                        frame.Push(op switch
                        {
                            HelixOpCode.Lt => l < r,
                            HelixOpCode.Gt => l > r,
                            HelixOpCode.Le => l <= r,
                            _ => l >= r,
                        });
                        break;
                    }

                // ---- Steuerfluss ----
                case HelixOpCode.Br:
                    frame.Pc = ReadU32(frame);
                    break;
                case HelixOpCode.BrTrue:
                    {
                        int target = ReadU32(frame);
                        if (frame.Pop() is true) frame.Pc = target;
                        break;
                    }
                case HelixOpCode.BrFalse:
                    {
                        int target = ReadU32(frame);
                        if (frame.Pop() is not true) frame.Pc = target;
                        break;
                    }

                // ---- Felder ----
                case HelixOpCode.LdFld:
                    {
                        var field = declaringType.ResolveFieldRef(Archives, ReadU32(frame))!;
                        var receiver = frame.Pop();
                        if (receiver is null)
                            ThrowRuntime(frame, "System.NullReferenceException", "Zugriff auf ein Feld von 'null'.");
                        if (receiver is not HelixInstance receiverInstance)
                            throw new HelixRuntimeException(
                                $"Feldzugriff '{field.DeclaringType.FullName}::{field.Name}' auf einen Nicht-Objekt-Wert in {declaringType.FullName}::{frame.Method.Name}.");
                        frame.Push(receiverInstance.Fields[field.Slot]);
                        break;
                    }
                case HelixOpCode.StFld:
                    {
                        var field = declaringType.ResolveFieldRef(Archives, ReadU32(frame))!;
                        object? value = frame.Pop();
                        var receiver = frame.Pop();
                        if (receiver is null)
                            ThrowRuntime(frame, "System.NullReferenceException", "Zugriff auf ein Feld von 'null'.");
                        if (receiver is not HelixInstance receiverInstance)
                            throw new HelixRuntimeException(
                                $"Feldzugriff '{field.DeclaringType.FullName}::{field.Name}' auf einen Nicht-Objekt-Wert in {declaringType.FullName}::{frame.Method.Name}.");
                        receiverInstance.Fields[field.Slot] = value;
                        break;
                    }
                case HelixOpCode.LdSFld:
                    {
                        var field = declaringType.ResolveFieldRef(Archives, ReadU32(frame))!;
                        field.DeclaringType.EnsureInitialized(this);
                        frame.Push(field.DeclaringType.StaticStorage[field.StaticSlot]);
                        break;
                    }
                case HelixOpCode.StSFld:
                    {
                        var field = declaringType.ResolveFieldRef(Archives, ReadU32(frame))!;
                        field.DeclaringType.EnsureInitialized(this);
                        field.DeclaringType.StaticStorage[field.StaticSlot] = frame.Pop();
                        break;
                    }

                // ---- Arrays ----
                case HelixOpCode.NewArr:
                    {
                        string elemTypeRef = declaringType.TypeRefs[ReadU32(frame)];
                        int length = RequireInt(frame, frame.Pop(), op);
                        if (length < 0)
                            ThrowRuntime(frame, "System.IndexOutOfRangeException", "Die Array-Größe darf nicht negativ sein.");
                        frame.Push(Heap.AllocateArray(elemTypeRef, length));
                        break;
                    }
                case HelixOpCode.LdElem:
                    {
                        int index = RequireInt(frame, frame.Pop(), op);
                        var array = RequireArray(frame, frame.Pop());
                        if (index < 0 || index >= array.Length)
                            ThrowRuntime(frame, "System.IndexOutOfRangeException",
                                $"Der Index {index} liegt außerhalb des Bereichs (0 bis {array.Length - 1}).");
                        frame.Push(array.Data[index]);
                        break;
                    }
                case HelixOpCode.StElem:
                    {
                        object? value = frame.Pop();
                        int index = RequireInt(frame, frame.Pop(), op);
                        var array = RequireArray(frame, frame.Pop());
                        if (index < 0 || index >= array.Length)
                            ThrowRuntime(frame, "System.IndexOutOfRangeException",
                                $"Der Index {index} liegt außerhalb des Bereichs (0 bis {array.Length - 1}).");
                        array.Data[index] = value;
                        break;
                    }
                case HelixOpCode.LdLen:
                    frame.Push(RequireArray(frame, frame.Pop()).Length);
                    break;

                // ---- Aufrufe ----
                case HelixOpCode.NewObj:
                    {
                        var ctor = declaringType.ResolveMethodRef(Archives, ReadU32(frame))
                            ?? throw new HelixRuntimeException(
                                $"Der Konstruktor wurde nicht gefunden (Typ: {declaringType.FullName}).");
                        ctor.DeclaringType.EnsureInitialized(this);
                        var ctorArgs = frame.PopArgs(ctor.ParamTypeRefs.Length);
                        var instance = Heap.Allocate(ctor.DeclaringType);
                        var fullArgs = new object?[ctorArgs.Length + 1];
                        fullArgs[0] = instance;
                        Array.Copy(ctorArgs, 0, fullArgs, 1, ctorArgs.Length);
                        InvokeResolved(ctor, fullArgs);
                        frame.Push(instance);
                        break;
                    }
                case HelixOpCode.Call:
                    {
                        var method = declaringType.ResolveMethodRef(Archives, ReadU32(frame))!;
                        int argCount = method.ParamTypeRefs.Length + (method.IsStatic ? 0 : 1);
                        var args = frame.PopArgs(argCount);
                        if (method.IsStatic) method.DeclaringType.EnsureInitialized(this);
                        // Externe Methoden (Code == null) laufen über die Intrinsics.
                        object? result = InvokeResolved(method, args);
                        if (method.ReturnTypeRef != "void") frame.Push(result);
                        break;
                    }
                case HelixOpCode.CallVirt:
                    {
                        var declared = declaringType.ResolveMethodRef(Archives, ReadU32(frame))!;
                        var args = frame.PopArgs(declared.ParamTypeRefs.Length);
                        var receiver = frame.Pop();
                        if (receiver is null)
                            ThrowRuntime(frame, "System.NullReferenceException",
                                $"Es wurde versucht, '{declared.Name}' auf null aufzurufen.");

                        RuntimeMethod method;
                        var sanitizedRefs = SanitizeTypeParameters(declared.ParamTypeRefs);
                        if (receiver is HelixInstance receiverInstance)
                        {
                            // Virtueller Dispatch ab der tatsächlichen Laufzeitklasse.
                            method = receiverInstance.Type.FindMethodInChain(declared.Name, sanitizedRefs)
                                ?? ThrowRuntime<RuntimeMethod>(frame, "System.InvalidOperationException",
                                    $"Die Methode '{declared.Name}' wurde in der Vererbungskette nicht gefunden.");
                        }
                        else
                        {
                            // Primitive Empfänger (int, bool, string, …) haben
                            // keine Laufzeitklasse – sie dispatchen über ihre
                            // Brückenklasse der BCL (dort liegen die echten
                            // Implementierungen, z. B. Int32::ToString).
                            // Fallback: die deklarierte Methode (System.Object).
                            method = declared;
                            string? bridgeName = receiver switch
                            {
                                int => "System.Int32",
                                long => "System.Int64",
                                byte => "System.Byte",
                                double => "System.Double",
                                char => "System.Char",
                                bool => "System.Boolean",
                                string => "System.String",
                                _ => null,
                            };
                            if (bridgeName != null)
                            {
                                // String.ToString() liefert den String selbst
                                // (die BCL-Brücke hat kein ToString-Member).
                                if (receiver is string s2 && declared.Name == "ToString")
                                {
                                    frame.Push(s2);
                                    break;
                                }
                                var bridge = Archives.FindType(bridgeName);
                                var gefunden = bridge?.FindMethodInChain(declared.Name, sanitizedRefs);
                                if (gefunden != null) method = gefunden;
                            }
                        }

                        var fullArgs = new object?[args.Length + 1];
                        fullArgs[0] = receiver;
                        Array.Copy(args, 0, fullArgs, 1, args.Length);
                        object? result = InvokeResolved(method, fullArgs);
                        if (method.ReturnTypeRef != "void") frame.Push(result);
                        break;
                    }
                case HelixOpCode.NewDelegate:
                    {
                        // Delegat erzeugen: Methodenreferenz auflösen; bei
                        // Instanzmethoden liegt der Empfänger oben auf dem Stapel.
                        var method = declaringType.ResolveMethodRef(Archives, ReadU32(frame))!;
                        object? target = method.IsStatic ? null : frame.Pop();
                        frame.Push(new HelixDelegate(target, method));
                        break;
                    }
                case HelixOpCode.CallDelegate:
                    {
                        // Delegat aufrufen: Delegat + Argumente vom Stapel.
                        // Der Empfänger steckt IM Delegaten (Target), nicht
                        // auf dem Stapel – daher immer N Argumente poppen.
                        var delegat = (HelixDelegate)frame.Pop()!;
                        int count = delegat.Method.ParamTypeRefs.Length;
                        var argValues = frame.PopArgs(count);

                        object? result;
                        if (delegat.Method.IsStatic)
                        {
                            result = InvokeResolved(delegat.Method, argValues);
                        }
                        else
                        {
                            var voll = new object?[argValues.Length + 1];
                            voll[0] = delegat.Target;
                            Array.Copy(argValues, 0, voll, 1, argValues.Length);
                            result = InvokeResolved(delegat.Method, voll);
                        }
                        if (delegat.Method.ReturnTypeRef != "void") frame.Push(result);
                        break;
                    }
                case HelixOpCode.CallIntr:
                    {
                        string intrinsicName = declaringType.Strings[ReadU32(frame)];
                        if (!Intrinsics.TryGet(intrinsicName, out int arity, out var intrinsic))
                            throw new HelixRuntimeException($"Unbekannter Intrinsic '{intrinsicName}'.");
                        var args = frame.PopArgs(arity);
                        object? result;
                        try
                        {
                            result = intrinsic(this, args);
                        }
                        catch (IntrinsicThrowSignal thrown)
                        {
                            // Der Intrinsic will eine HCS-Ausnahme werfen.
                            ThrowFromOpcode(thrown.Exception, frame);
                            break; // unerreichbar, zur Beruhigung des Compilers
                        }
                        if (result != IntrinsicRegistry.VoidResult) frame.Push(result);
                        break;
                    }
                case HelixOpCode.Ret:
                    if (frame.Method.Code != null && frame.Method.Code.Length > 0
                        && frame.Method.Code[0] == (byte)HelixOpCode.GeneratorFrame)
                    {
                        // Iterator-Ende (Rumpf-Ende oder yield break): fertig,
                        // ohne Rückgabewert — der Stapel ist bewusst leer.
                        return null;
                    }
                    return frame.Method.ReturnTypeRef == "void" ? null : frame.Pop();

                case HelixOpCode.GeneratorFrame:
                    // Iterator-Markierung: beim Fortsetzen ein No-op (der
                    // Aufruf ist bereits in InvokeResolved abgefangen).
                    break;

                case HelixOpCode.YieldReturn:
                    {
                        // yield return: Wert liefern und den Frame einfrieren.
                        // frame.Pc steht bereits auf der nächsten Instruktion —
                        // MoveNext setzt genau dort fort.
                        object? value = frame.Pop();
                        return new GeneratorSuspended(value);
                    }

                // ---- Ausnahmen und Typen ----
                case HelixOpCode.Throw:
                    {
                        object? thrownValue = frame.Pop();
                        if (thrownValue is not HelixInstance exception)
                        {
                            ThrowRuntime(frame, "System.InvalidOperationException",
                                "Nur Ausnahmeobjekte können geworfen werden.");
                            return null; // ThrowRuntime wirft immer – nur für den Compiler
                        }
                        ThrowFromOpcode(exception, frame);
                        break;
                    }
                case HelixOpCode.CastClass:
                    {
                        string targetName = declaringType.TypeRefName(ReadU32(frame));
                        object? value = frame.Pop();

                        // Numerische Umwandlungen (explizite Casts wie (int)d):
                        if (targetName == "double" && value is int or char or long) { frame.Push(AsDouble(value)); break; }
                        if (targetName == "long" && value is int or char or byte) { frame.Push(AsLong(value)); break; }
                        if (targetName == "long" && value is double d) { frame.Push((long)d); break; }
                        if (targetName == "int" && value is long l2) { frame.Push((int)l2); break; }
                        if (targetName == "int" && value is double d2) { frame.Push((int)d2); break; }
                        if (targetName == "int" && value is char c3) { frame.Push((int)c3); break; }
                        if (targetName == "char" && value is int i2) { frame.Push((char)i2); break; }
                        if (targetName == "char" && value is double d3) { frame.Push((char)d3); break; }

                        // Typparameter-Ziele ("E" in generischen Methoden) sind
                        // zur Laufzeit unbestimmt — der Cast prüft dann nichts
                        // (typgelöscht; die Typsicherheit kommt aus der
                        // Kompilierzeit).
                        if (IsTypeUnknown(targetName))
                        {
                            frame.Push(value);
                            break;
                        }
                        if (MatchesType(value, targetName))
                        {
                            frame.Push(value);
                        }
                        else
                        {
                            ThrowRuntime(frame, "System.InvalidCastException",
                                $"Das Objekt vom Typ '{TypeNameOf(value)}' kann nicht nach '{targetName}' umgewandelt werden.");
                        }
                        break;
                    }
                case HelixOpCode.IsInst:
                    {
                        string targetName = declaringType.TypeRefName(ReadU32(frame));
                        object? value = frame.Pop();
                        frame.Push(MatchesType(value, targetName));
                        break;
                    }

                default:
                    throw new HelixRuntimeException(
                        $"Unbekannter Opcode {(byte)op} in {declaringType.FullName}::{frame.Method.Name}.");
            }
        }
    }

    /// <summary>Führt eine gefundene Methode aus: Bytecode direkt, externe als Intrinsic.</summary>
    private object? InvokeResolved(RuntimeMethod method, object?[] args)
    {
        if (method.Code != null)
        {
            // Iterator-Methode (erste Instruktion GeneratorFrame): den Rumpf
            // NICHT ausführen — nur (Methode + Argumente) verpacken. Der
            // Elementtyp kommt aus dem Rückgabetyp (IEnumerable<T>).
            if (method.Code[0] == (byte)HelixOpCode.GeneratorFrame)
            {
                // Die Instanz ist typgelöscht — System.Object als Typparameter
                // genügt; der Dispatch läuft über Methodennamen.
                int handle = RegisterGeneratorState(method, args);
                return CreateInstanceWithFields("System.Linq.YieldSequence<System.Object>", handle);
            }
            return ExecuteMethod(method, args);
        }
        return InvokeIntrinsic(method, args);
    }

    private object? InvokeIntrinsic(RuntimeMethod method, object?[] args)
    {
        if (!Intrinsics.TryGet(method.IntrinsicName, out int arity, out var intrinsic))
            throw new HelixRuntimeException($"Unbekannter Intrinsic '{method.IntrinsicName}'.");
        return intrinsic(this, args);
    }

    // ==================================================================
    // Hilfsfunktionen für Opcodes
    // ==================================================================

    /// <summary>Liest eine 64-Bit-Ganzzahl (long).</summary>
    private static long ReadI8(Frame frame)
    {
        var code = frame.Method.Code!;
        int pc = frame.Pc;
        long value = code[pc] | (code[pc + 1] << 8) | ((long)code[pc + 2] << 16) | ((long)code[pc + 3] << 24)
                     | ((long)code[pc + 4] << 32) | ((long)code[pc + 5] << 40) | ((long)code[pc + 6] << 48)
                     | ((long)code[pc + 7] << 56);
        frame.Pc = pc + 8;
        return value;
    }

    /// <summary>Liest einen 8-Byte-IEEE-double.</summary>
    private static double ReadR8(Frame frame)
    {
        var code = frame.Method.Code!;
        int pc = frame.Pc;
        long bits = code[pc] | (code[pc + 1] << 8) | ((long)code[pc + 2] << 16) | ((long)code[pc + 3] << 24)
                    | ((long)code[pc + 4] << 32) | ((long)code[pc + 5] << 40) | ((long)code[pc + 6] << 48)
                    | ((long)code[pc + 7] << 56);
        frame.Pc = pc + 8;
        return BitConverter.Int64BitsToDouble(bits);
    }

    /// <summary>Gehört der Wert zu den Gleitkommazahlen?</summary>
    private static bool IsFloating(object? value) => value is double or float;

    /// <summary>Promotiert int/char/byte/long zu long.</summary>
    private static long AsLong(object? value) => value switch
    {
        long l => l,
        int i => i,
        char c => c,
        byte b => b,
        _ => 0,
    };

    /// <summary>Gehört der Wert zu den Ganzzahlen (int/char)?</summary>
    private static bool IsIntegral(object? value) => value is int or char;

    /// <summary>Promotiert int/char zu double (char wie in C# über int).</summary>
    private static double AsDouble(object? value) => value switch
    {
        double d => d,
        char c => c,
        int i => i,
        long l => l,
        byte b => b,
        _ => 0,
    };

    /// <summary>Promotiert char zu int (C#: char-Arithmetik ergibt int).</summary>
    private static int AsInt(object? value) => value switch
    {
        char c => c,
        int i => i,
        _ => 0,
    };

    private static int ReadI4(Frame frame)
    {
        var code = frame.Method.Code!;
        int pc = frame.Pc;
        int value = code[pc] | (code[pc + 1] << 8) | (code[pc + 2] << 16) | (code[pc + 3] << 24);
        frame.Pc = pc + 4;
        return value;
    }

    private static int ReadU32(Frame frame) => ReadI4(frame);

    private static int ReadU16(Frame frame)
    {
        var code = frame.Method.Code!;
        int pc = frame.Pc;
        int value = code[pc] | (code[pc + 1] << 8);
        frame.Pc = pc + 2;
        return value;
    }

    private int RequireInt(Frame frame, object? value, HelixOpCode op)
    {
        if (value is int i) return i;
        if (value is char c) return c; // char promoted zu int (C#-Semantik)
        if (value is byte b) return b;
        ThrowRuntime(frame, "System.InvalidOperationException",
            $"Die Instruktion '{op}' braucht einen int-Wert (gefunden: {TypeNameOf(value)}).");
        return 0; // unerreichbar
    }

    private HelixArray RequireArray(Frame frame, object? value)
    {
        if (value is HelixArray array) return array;
        ThrowRuntime(frame, "System.InvalidOperationException",
            $"Ein Array wird benötigt (gefunden: {TypeNameOf(value)}).");
        return null!; // unerreichbar
    }

    private int ThrowDivideByZero(Frame frame)
    {
        ThrowRuntime(frame, "System.DivideByZeroException", "Division durch Null.");
        return 0; // unerreichbar
    }

    /// <summary>Wirft eine HCS-Ausnahme aus dem Opcode-Kontext heraus.</summary>
    private void ThrowRuntime(Frame frame, string typeName, string message)
    {
        var exception = CreateRuntimeException(typeName, message);
        ThrowFromOpcode(exception, frame);
    }

    /// <summary>Variante mit Rückgabewert, damit sie in Ausdrücken genutzt werden kann.</summary>
    private T ThrowRuntime<T>(Frame frame, string typeName, string message)
    {
        ThrowRuntime(frame, typeName, message);
        throw new InvalidOperationException("unerreichbar");
    }

    /// <summary>Erzeugt eine Instanz einer BCL-Ausnahmeklasse (z. B. für Laufzeitfehler).</summary>
    public HelixInstance CreateRuntimeException(string typeName, string message)
    {
        var type = Archives.FindType(typeName)
            ?? throw new HelixRuntimeException($"Ausnahmetyp '{typeName}' ist nicht geladen (BCL fehlt?).");
        var ctor = type.FindMethodInChain(".ctor", new[] { "string" })
                   ?? type.FindMethodInChain(".ctor", Array.Empty<string>());
        if (ctor is null)
        {
            throw new HelixRuntimeException($"Der Ausnahmetyp '{typeName}' hat keinen passenden Konstruktor.");
        }
        var instance = Heap.Allocate(type);
        var args = ctor.ParamTypeRefs.Length == 1
            ? new object?[] { instance, message }
            : new object?[] { instance };
        ExecuteMethod(ctor, args);
        return instance;
    }

    /// <summary>Intrinsics erzeugen hiermit HCS-Ausnahmen (werden im CallIntr-Handler umgewandelt).</summary>
    public IntrinsicThrowSignal CreateIntrinsicThrow(string typeName, string message)
        => new(CreateRuntimeException(typeName, message));

    /// <summary>Löst das Werfen einer Ausnahme aus (mit Trace-Erfassung).</summary>
    /// <summary>
    /// Baut das Signal für einen Wurf (Trace erfassen + stackTrace-Feld am
    /// Ausnahmeobjekt vermerken), wirft aber noch nicht — so kann der
    /// Aufrufer das Signal durch die eigene Handler-Suche schicken.
    /// </summary>
    private HelixThrowSignal BuildThrowSignal(HelixInstance exception, Frame frame)
    {
        var trace = CaptureTrace(frame, frame.LastInstrStart);

        // Der Stack Trace wird beim ERSTEN Werfen am Ausnahmeobjekt
        // vermerkt (wie in .NET): Ein erneutes Werfen ("rethrow") bewahrt
        // die ursprüngliche Stelle. Der Trace ist über die Property
        // System.Exception.StackTrace lesbar.
        var feld = exception.Type.FindFieldInChain("stackTrace");
        if (feld != null && feld.Slot >= 0 && feld.Slot < exception.Fields.Length)
        {
            object? existing = exception.Fields[feld.Slot];
            if (existing is null or "")
            {
                var lines = new System.Text.StringBuilder();
                for (int i = 0; i < trace.Count; i++)
                {
                    lines.Append(trace[i].Format());
                    lines.Append('\n');
                }
                exception.Fields[feld.Slot] = lines.ToString();
            }
        }

        return new HelixThrowSignal(exception, frame, frame.LastInstrStart, trace);
    }

    /// <summary>Wirft eine HCS-Ausnahme aus dem Opcode-Kontext heraus.</summary>
    private void ThrowFromOpcode(HelixInstance exception, Frame frame)
    {
        throw BuildThrowSignal(exception, frame);
    }

    /// <summary>Erfasst die Aufrufkette (innerste Frame zuerst).</summary>
    private List<StackTraceEntry> CaptureTrace(Frame origin, int originOffset)
    {
        var trace = new List<StackTraceEntry>();
        for (int i = _frames.Count - 1; i >= 0; i--)
        {
            var f = _frames[i];
            int offset = ReferenceEquals(f, origin) ? originOffset : f.LastInstrStart;
            var (file, line) = GetSourceLocation(f.Method, offset);
            trace.Add(new StackTraceEntry(f.Method, file, line));
        }
        return trace;
    }

    /// <summary>Sucht Datei+Zeile für einen Bytecode-Offset (Debug-Information).</summary>
    public (string? File, int Line) GetSourceLocation(RuntimeMethod method, int offset)
    {
        string? file = null;
        int line = 0;
        foreach (var entry in method.Lines)
        {
            if (entry.IlOffset > offset) break;
            file = method.SourceFiles[entry.SourceFileIndex];
            line = entry.Line;
        }
        return (file, line);
    }

    // ==================================================================
    // Wertehilfen
    // ==================================================================

    /// <summary>Vergleichssemantik von ==: Werte bei Primitives/Strings, sonst Referenz.</summary>
    public bool ValuesEqual(object? left, object? right)
    {
        if (left is string ls && right is string rs) return ls == rs;
        if (left is long || right is long) return AsLong(left) == AsLong(right);
        // Delegaten: Referenzvergleich (gleiche Methode + Empfänger).
        if (left is HelixDelegate || right is HelixDelegate) return ReferenceEquals(left, right);
        if (IsIntegral(left) && IsIntegral(right)) return AsInt(left) == AsInt(right);
        if (IsFloating(left) || IsFloating(right))
        {
            if (IsIntegral(left) || IsIntegral(right) || IsFloating(right))
                return AsDouble(left) == AsDouble(right);
        }
        if (left is bool lb && right is bool rb) return lb == rb;
        return ReferenceEquals(left, right);
    }

    /// <summary>Wandelt einen Wert für Ausgabe/Verkettung in einen String.</summary>
    public string ValueToStringForConcat(object? value)
    {
        switch (value)
        {
            case null: return "";
            case string s: return s;
            case int i: return i.ToString(CultureInfo.InvariantCulture);
            case long l: return l.ToString(CultureInfo.InvariantCulture);
            case double d: return d.ToString(CultureInfo.InvariantCulture);
            case char c: return c.ToString();
            case bool b: return b ? "true" : "false";
            case HelixArray array: return array.ElementTypeRef + "[]";
            case HelixInstance instance: return InvokeToString(instance);
            default: return value.ToString() ?? "";
        }
    }

    /// <summary>ToDisplayString ist identisch zur Verkettungs-Konvertierung.</summary>
    public string ToDisplayString(object? value) => ValueToStringForConcat(value);

    /// <summary>Ruft ToString() virtuell auf (Override wird berücksichtigt).</summary>
    private string InvokeToString(HelixInstance instance)
    {
        var method = instance.Type.FindMethodInChain("ToString", Array.Empty<string>());
        if (method is null) return instance.Type.FullName;
        if (method.Code != null)
        {
            var result = ExecuteMethod(method, new object?[] { instance });
            return result as string ?? instance.Type.FullName;
        }
        // Externe Basisimplementierung: Typname.
        return instance.Type.FullName;
    }

    /// <summary>Erzeugt ein System.Type-Objekt (Konvention: Feld 0 = Typname).</summary>
    public HelixInstance CreateTypeInstance(RuntimeType runtimeType)
    {
        var typeType = Archives.LoadType("System.Type");
        var instance = Heap.Allocate(typeType);
        if (typeType.InstanceFieldCount > 0) instance.Fields[0] = runtimeType.FullName;
        return instance;
    }

    /// <summary>Typprüfung für CastClass/IsInst anhand des rohen Typnamens.</summary>
    /// <summary>
    /// Ersetzt Typparameter-Typverweise ("T" in "Func<T, string>") durch die
    /// Wildcard "*" — der virtuelle Dispatch matcht sie typgelöscht.
    /// </summary>
    private IReadOnlyList<string> SanitizeTypeParameters(IReadOnlyList<string> paramTypeRefs)
    {
        bool needed = false;
        foreach (var p in paramTypeRefs)
        {
            if (IsTypeUnknown(p)) { needed = true; break; }
        }
        if (!needed) return paramTypeRefs;
        var list = new List<string>();
        foreach (var p in paramTypeRefs)
        {
            list.Add(IsTypeUnknown(p) ? "*" : p);
        }
        return list;
    }

    /// <summary>
    /// true, wenn der Typ-Name zur Laufzeit unbestimmt ist (Typparameter wie
    /// "E" in generischen Methoden): kein Primitiv und in keinem Archiv.
    /// </summary>
    private bool IsTypeUnknown(string typeName)
    {
        switch (typeName)
        {
            case "int": case "long": case "double": case "char":
            case "byte": case "bool": case "string": case "object":
                return false;
        }
        return Archives.FindType(typeName) == null;
    }

    private bool MatchesType(object? value, string typeName)
    {
        // ValueType und Enum: alle Primitives passen.
        if (typeName == "System.ValueType" && value is int or double or char or bool) return true;
        if (typeName == "System.Enum" && value is int) return true;
        // System.Delegate: Basisklasse aller Delegat-Werte.
        if (typeName == "System.Delegate" && value is HelixDelegate) return true;

        switch (value)
        {
            case null: return false;
            case int when typeName == "int" || typeName == "object": return true;
            case long when typeName == "long" || typeName == "object" || typeName == "System.ValueType": return true;
            case double when typeName == "double" || typeName == "object": return true;
            case char when typeName == "char" || typeName == "object": return true;
            case byte when typeName == "byte" || typeName == "object": return true;
            case bool when typeName == "bool" || typeName == "object": return true;
            case string when typeName == "string" || typeName == "object": return true;
            case HelixArray array:
                if (typeName == "object") return true;
                return typeName == array.ElementTypeRef + "[]";
            case HelixDelegate:
                if (typeName == "object") return true;
                var delegatTyp = Archives.FindType(typeName);
                if (delegatTyp != null && delegatTyp.IsDelegate) return true;
                // Generische Delegat-Typen (Action<string>, Func<int, int>)
                // sind zur Laufzeit typgelöscht — die Basis (Action, Func)
                // entscheidet, ob der Wert ein passender Delegat ist.
                int delegateLtIndex = typeName.IndexOf('<');
                if (delegateLtIndex > 0)
                {
                    var basisTyp = Archives.FindType(typeName[..delegateLtIndex]);
                    return basisTyp != null && basisTyp.IsDelegate;
                }
                return false;
            case HelixInstance instance:
                if (typeName == "object") return true;
                var targetType = Archives.FindType(typeName);
                if (targetType != null && targetType.IsAssignableFrom(instance.Type)) return true;
                // Generische is-Ziele im Typparameter-Kontext ("is List<T>" in
                // einer generischen Klasse) sind typgelöscht: Der TypRef hält
                // den Platzhalter ("List<T>") — die Basis entscheidet über
                // den Namen der konkreten Instanz ("List<int>").
                int instanceLtIndex = typeName.IndexOf('<');
                if (instanceLtIndex > 0)
                {
                    return instance.Type.FullName.StartsWith(typeName[..instanceLtIndex] + "<", System.StringComparison.Ordinal);
                }
                return false;
            default:
                // enum-Werte sind zur Laufzeit ints – ein int passt in jeden enum-Typ.
                if (value is int)
                {
                    var enumType = Archives.FindType(typeName);
                    return enumType != null && enumType.IsEnum;
                }
                return typeName == "object";
        }
    }

    private static string TypeNameOf(object? value) => value switch
    {
        null => "null",
        int => "int",
        long => "long",
        double => "double",
        char => "char",
        bool => "bool",
        string => "string",
        HelixArray array => array.ElementTypeRef + "[]",
        HelixDelegate => "delegate",
        HelixInstance instance => instance.Type.FullName,
        _ => value.GetType().Name,
    };

    // ==================================================================
    // Reflection: Packages inspizieren
    //
    // LoadPackage lädt eine .hxa-Datei NUR zum Lesen der Metadaten – sie
    // wird NICHT in das Archiv-Set der VM aufgenommen und kann keine Typen
    // liefern, die im laufenden Programm ausführbar wären. So lassen sich
    // fremde Packages inspizieren, ohne den Ausführungskontext zu ändern.
    // ==================================================================

    private readonly List<ArchiveReader> _reflectionPackages = new();
    private readonly List<TypeDefinition> _reflectionTypes = new();

    /// <summary>Registriert ein Package für Reflection (Deduplizierung per Referenz).</summary>
    public int ReflectionRegisterPackage(ArchiveReader reader)
    {
        int index = _reflectionPackages.IndexOf(reader);
        if (index >= 0) return index;
        _reflectionPackages.Add(reader);
        return _reflectionPackages.Count - 1;
    }

    /// <summary>Liefert das Package zu einem Handle.</summary>
    public ArchiveReader ReflectionGetPackage(int handle)
    {
        if (handle < 0 || handle >= _reflectionPackages.Count)
            throw new HelixRuntimeException($"Unbekanntes Package-Handle {handle}.");
        return _reflectionPackages[handle];
    }

    /// <summary>Registriert eine Typdefinition für Reflection.</summary>
    public int ReflectionRegisterType(TypeDefinition definition)
    {
        _reflectionTypes.Add(definition);
        return _reflectionTypes.Count - 1;
    }

    /// <summary>Liefert die Typdefinition zu einem Handle.</summary>
    public TypeDefinition ReflectionGetType(int handle)
    {
        if (handle < 0 || handle >= _reflectionTypes.Count)
            throw new HelixRuntimeException($"Unbekanntes Typ-Handle {handle}.");
        return _reflectionTypes[handle];
    }

    private readonly List<System.IO.FileStream> _openFiles = new();

    /// <summary>Öffnet eine Datei und liefert das Handle (Index in _offeneDateien).
    /// Modus: 0 = lesen, 1 = erstellen/überschreiben, 2 = anhängen.</summary>
    public int DateiÖffnen(string path, int modus)
    {
        try
        {
            var stream = modus switch
            {
                1 => new System.IO.FileStream(path, System.IO.FileMode.Create, System.IO.FileAccess.Write),
                2 => new System.IO.FileStream(path, System.IO.FileMode.Append, System.IO.FileAccess.Write),
                _ => new System.IO.FileStream(path, System.IO.FileMode.Open, System.IO.FileAccess.Read),
            };
            _openFiles.Add(stream);
            return _openFiles.Count - 1;
        }
        catch (System.IO.FileNotFoundException)
        {
            throw new HelixRuntimeException("FILE_NOT_FOUND:" + path);
        }
        catch (Exception ex)
        {
            throw new HelixRuntimeException("FILE_ERROR:" + ex.Message);
        }
    }

    /// <summary>Liefert den offenen Datei-Stream zu einem Handle.</summary>
    public System.IO.FileStream GetFile(int handle)
    {
        if (handle < 0 || handle >= _openFiles.Count || _openFiles[handle] == null)
            throw new HelixRuntimeException($"Ungültiger Datei-Handle {handle} (Datei bereits geschlossen?).");
        return _openFiles[handle];
    }

    /// <summary>
    /// Schließt eine Datei (Handle wird ungültig). Idempotent: Ein zweites
    /// Schließen ist kein Fehler (using + explizites Close kommen beide vor).
    /// </summary>
    public void DateiSchließen(int handle)
    {
        if (handle < 0 || handle >= _openFiles.Count || _openFiles[handle] == null)
            return; // bereits geschlossen — kein Fehler
        _openFiles[handle].Dispose();
        _openFiles[handle] = null!;
    }

    // ---- Sockets (rohe Handles für System.Net.Socket) ----------------------

    private readonly Dictionary<int, System.Net.Sockets.Socket> _offeneSockets = new();
    private int _nextSocketHandle = 1;

    /// <summary>Registriert einen Socket und liefert das Handle.</summary>
    internal int RegisterSocket(System.Net.Sockets.Socket socket)
    {
        int handle = _nextSocketHandle;
        _nextSocketHandle = _nextSocketHandle + 1;
        _offeneSockets[handle] = socket;
        return handle;
    }

    /// <summary>Liefert den offenen Socket zu einem Handle.</summary>
    internal System.Net.Sockets.Socket GetSocket(int handle)
    {
        if (!_offeneSockets.TryGetValue(handle, out var socket) || socket == null)
            throw new HelixRuntimeException($"Ungültiger Socket-Handle {handle} (bereits geschlossen?).");
        return socket;
    }

    /// <summary>Gibt den Handle frei (idempotent — doppeltes Schließen ist kein Fehler).</summary>
    internal void ReleaseSocket(int handle)
    {
        _offeneSockets.Remove(handle);
    }

    // ---- Generators (yield) -------------------------------------------------
    // Ein Iterator-Aufruf verpackt nur (Methode + Argumente); GetEnumerator
    // erzeugt einen frischen Frame, der eingefroren wird. MoveNext setzt ihn
    // fort, bis zum nächsten yield (wieder einfrieren) oder bis zum Ende.
    // Die geparkten Frames sind GC-Wurzeln (siehe GetGcRoots).

    internal sealed class GeneratorState
    {
        public RuntimeMethod Method = null!;
        public object?[] Args = Array.Empty<object?>();
    }

    private sealed class GeneratorSuspended
    {
        public GeneratorSuspended(object? value) { Value = value; }
        public object? Value { get; }
    }

    private readonly List<GeneratorState?> _generatorStates = new();
    private readonly List<Frame?> _parkedGenerators = new();
    private int _nextGeneratorHandle = 1;

    private int RegisterGeneratorState(RuntimeMethod method, object?[] args)
    {
        int handle = _nextGeneratorHandle;
        _nextGeneratorHandle = _nextGeneratorHandle + 1;
        while (_generatorStates.Count <= handle) { _generatorStates.Add(null); }
        _generatorStates[handle] = new GeneratorState { Method = method, Args = args };
        return handle;
    }

    internal GeneratorState GetGeneratorState(int handle)
    {
        if (handle < 1 || handle >= _generatorStates.Count || _generatorStates[handle] == null)
            throw new HelixRuntimeException($"Ungültiger Generator-Handle {handle}.");
        return _generatorStates[handle]!;
    }

    /// <summary>Friert einen Frame ein und liefert das Handle (Feld 0 des Enumerators).</summary>
    internal int ParkGenerator(Frame frame)
    {
        int handle = _nextGeneratorHandle;
        _nextGeneratorHandle = _nextGeneratorHandle + 1;
        while (_parkedGenerators.Count <= handle) { _parkedGenerators.Add(null); }
        _parkedGenerators[handle] = frame;
        return handle;
    }

    // ---- Externe Prozesse ---------------------------------------------------

    internal sealed class LaufenderProzess
    {
        public System.Diagnostics.Process Prozess = null!;
        public System.Text.StringBuilder Ausgabe = new();
    }

    private readonly Dictionary<int, LaufenderProzess> _laufendeProzesse = new();
    private int _naechsterProzessHandle = 1;

    internal int ProzessStarten(string fileName, string arguments)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
        };
        var prozess = new System.Diagnostics.Process { StartInfo = psi };
        var zustand = new LaufenderProzess { Prozess = prozess };
        prozess.OutputDataReceived += (_, e) =>
        {
            if (e.Data != null) { zustand.Ausgabe.AppendLine(e.Data); }
        };
        prozess.Start();
        prozess.BeginOutputReadLine();
        int handle = _naechsterProzessHandle;
        _naechsterProzessHandle = _naechsterProzessHandle + 1;
        _laufendeProzesse[handle] = zustand;
        return handle;
    }

    internal LaufenderProzess ProzessAbrufen(int handle)
    {
        if (!_laufendeProzesse.TryGetValue(handle, out var zustand) || zustand == null)
            throw new HelixRuntimeException($"Ungültiger Prozess-Handle {handle}.");
        return zustand;
    }

    /// <summary>Setzt einen eingefrorenen Generator-Frame fort (MoveNext):
    /// true = neues Element (steht danach in Fields[1] des Enumerators),
    /// false = der Iterator ist zu Ende.</summary>
    internal bool ResumeGenerator(HelixInstance enumerator)
    {
        if (enumerator.Fields.Length == 0 || enumerator.Fields[0] is not int handle) return false;
        if (handle < 1 || handle >= _parkedGenerators.Count || _parkedGenerators[handle] is not Frame frame) return false;
        _parkedGenerators[handle] = null;
        object? result = RunFrame(frame);
        if (result is GeneratorSuspended suspended)
        {
            // WIEDER am SELBEN Slot einfrieren — der Enumerator behält
            // seinen Handle (Fields[0] bleibt gültig).
            _parkedGenerators[handle] = frame;
            if (enumerator.Fields.Length > 1) { enumerator.Fields[1] = suspended.Value; }
            return true;
        }
        return false;
    }

    /// <summary>
    /// Erzeugt eine Instanz einer BCL-Klasse und füllt die Instanzfelder
    /// (Konvention: Feld 0 = Handle, wie bei System.Type).
    /// </summary>
    public HelixInstance CreateInstanceWithFields(string typeName, params object?[] fieldValues)
    {
        var typ = Archives.LoadType(typeName);
        var instance = Heap.Allocate(typ);
        for (int i = 0; i < fieldValues.Length && i < instance.Fields.Length; i++)
        {
            instance.Fields[i] = fieldValues[i];
        }
        return instance;
    }

    // ==================================================================
    // GC-Roots und Debugger-Unterstützung
    // ==================================================================

    /// <summary>Alle aktuell erreichbaren Objekte (Root-Menge des GC).</summary>
    private IEnumerable<object?> GetGcRoots()
    {
        foreach (var frame in _frames)
        {
            foreach (var local in frame.Locals) yield return local;
            for (int i = 0; i < frame.Sp; i++) yield return frame.Stack[i];
        }
        foreach (var parked in _parkedGenerators)
        {
            if (parked is null) continue;
            foreach (var local in parked.Locals) yield return local;
            for (int i = 0; i < parked.Sp; i++) yield return parked.Stack[i];
        }
        foreach (var type in Archives.LoadedTypes)
        {
            if (type.StaticInitState >= 1)
            {
                foreach (var value in type.StaticStorage) yield return value;
            }
        }
        foreach (var temp in _tempRoots) yield return temp;
    }

    // ==================================================================
    // Temporäre GC-Roots für Werkzeuge (Debugger-Ausdrucksauswertung)
    // ==================================================================

    /// <summary>Aktuelle Anzahl Temp-Roots (Grundlinie für PopTempRootsTo).</summary>
    public int TempRootCount => _tempRoots.Count;

    /// <summary>
    /// Rootet einen Wert temporär. Nötig, wenn Werkzeuge (Debugger) Werte in
    /// .NET-Lokalen halten, während die VM weiterläuft – sonst könnte der GC
    /// das Objekt einsammeln, während es ausgewertet wird.
    /// </summary>
    public void PushTempRoot(object? value) => _tempRoots.Add(value);

    /// <summary>Räumt alle Temp-Roots ab der Grundlinie wieder ab.</summary>
    public void PopTempRootsTo(int count)
    {
        if (count < _tempRoots.Count)
        {
            _tempRoots.RemoveRange(count, _tempRoots.Count - count);
        }
    }

    /// <summary>Anzahl aktueller Frames (Debugger: Aufruftiefe).</summary>
    public int FrameCount => _frames.Count;

    /// <summary>Aktuelle Aufrufkette (innerste zuerst, für bt).</summary>
    public IReadOnlyList<Frame> Frames => _frames;

    /// <summary>Namen+Werte der lokalen Variablen eines Frames (Debugger).</summary>
    public IEnumerable<(string Name, object? Value)> GetFrameLocals(Frame frame)
    {
        foreach (var entry in frame.Method.LocalNames)
        {
            yield return (entry.Name, entry.Slot < frame.Locals.Length ? frame.Locals[entry.Slot] : null);
        }
    }
}
