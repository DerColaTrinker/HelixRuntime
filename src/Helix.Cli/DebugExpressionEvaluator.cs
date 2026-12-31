using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// Werten kleine Ausdrücke im Debugger aus ("p name", "p liste.Count",
/// "p array[0]"). Unterstützt: Literale, Bezeichner (lokale Variablen,
/// Parameter, this), Member-Zugriff (Felder, Properties, Length),
/// Elementzugriff und einfache Methodenaufrufe. Der Ausdruck wird mit dem
/// HCS-Parser gelesen und dynamisch gegen den aktuellen Frame ausgewertet.
/// </summary>
public static class DebugExpressionEvaluator
{
    public static string Evaluate(VirtualMachine vm, Frame frame, string expression)
    {
        var diagnostics = new DiagnosticBag();
        var source = new SourceText("<debugger>", expression);
        ExpressionSyntax ast;
        try
        {
            ast = new HelixParser(source, diagnostics).ParseExpressionForDebug();
        }
        catch (Exception ex)
        {
            return "Fehler beim Parsen: " + ex.Message;
        }
        if (diagnostics.HasErrors)
        {
            return "Fehler: " + diagnostics.Items.First(d => d.Severity == DiagnosticSeverity.Error).Message;
        }

        // Alle Zwischen- und Endergebnisse als GC-Roots sichern: Während der
        // Auswertung können Property-Getter/Methoden laufen und GCs auslösen –
        // ohne Rooting würde der Heap Objekte einsammeln, die wir noch brauchen.
        int rootBaseline = vm.TempRootCount;
        try
        {
            object? value = EvaluateNode(ast, vm, frame);
            return FormatValue(vm, value);
        }
        catch (IntrinsicThrowSignal thrown)
        {
            return "Ausnahme: " + vm.ToDisplayString(thrown.Exception);
        }
        catch (HelixThrowSignal thrown)
        {
            return "Ausnahme: " + vm.ToDisplayString(thrown.Exception);
        }
        catch (Exception ex)
        {
            return "Fehler: " + ex.Message;
        }
        finally
        {
            vm.PopTempRootsTo(rootBaseline);
        }
    }

    /// <summary>Wertet einen Knoten aus und rootet das Ergebnis (GC-Sicherheit).</summary>
    private static object? EvaluateNode(ExpressionSyntax node, VirtualMachine vm, Frame frame)
    {
        object? value = EvaluateNodeInner(node, vm, frame);
        vm.PushTempRoot(value);
        return value;
    }

    private static object? EvaluateNodeInner(ExpressionSyntax node, VirtualMachine vm, Frame frame)
    {
        switch (node)
        {
            case LiteralExpressionSyntax literal:
                return literal.Kind switch
                {
                    LiteralKind.Int => literal.IntValue,
                    LiteralKind.String => literal.StringValue,
                    LiteralKind.True => true,
                    LiteralKind.False => false,
                    _ => null,
                };

            case IdentifierExpressionSyntax identifier:
                return EvaluateIdentifier(identifier.Name, vm, frame);

            case ThisExpressionSyntax:
                if (frame.Method.IsStatic)
                    throw new HelixRuntimeException("'this' ist in statischen Methoden nicht verfügbar.");
                return frame.Locals[0];

            case MemberAccessExpressionSyntax memberAccess:
                {
                    var receiver = EvaluateNode(memberAccess.Receiver, vm, frame);
                    return EvaluateMember(receiver, memberAccess.MemberName, vm);
                }

            case ElementAccessExpressionSyntax elementAccess:
                {
                    var receiver = EvaluateNode(elementAccess.Receiver, vm, frame);
                    var index = EvaluateNode(elementAccess.Index, vm, frame);
                    if (receiver is HelixArray array && index is int i)
                    {
                        if (i < 0 || i >= array.Length)
                            throw new HelixRuntimeException($"Index {i} liegt außerhalb des Bereichs.");
                        return array.Data[i];
                    }
                    throw new HelixRuntimeException("Elementzugriff wird nur auf Arrays unterstützt.");
                }

            case InvocationExpressionSyntax invocation when invocation.Receiver is MemberAccessExpressionSyntax call:
                {
                    var receiver = EvaluateNode(call.Receiver, vm, frame);
                    var args = invocation.Arguments.Select(a => EvaluateNode(a, vm, frame)).ToArray();
                    return EvaluateCall(receiver, call.MemberName, args, vm, frame);
                }

            case BinaryExpressionSyntax binary:
                {
                    var left = EvaluateNode(binary.Left, vm, frame);
                    var right = EvaluateNode(binary.Right, vm, frame);
                    return binary.Op switch
                    {
                        BinaryOperatorKind.Add => left is string || right is string
                            ? vm.ValueToStringForConcat(left) + vm.ValueToStringForConcat(right)
                            : (object?)(RequireInt(left) + RequireInt(right)),
                        BinaryOperatorKind.Sub => RequireInt(left) - RequireInt(right),
                        BinaryOperatorKind.Mul => RequireInt(left) * RequireInt(right),
                        BinaryOperatorKind.Div => RequireInt(right) == 0
                            ? throw new HelixRuntimeException("Division durch Null.")
                            : RequireInt(left) / RequireInt(right),
                        BinaryOperatorKind.Mod => RequireInt(right) == 0
                            ? throw new HelixRuntimeException("Division durch Null.")
                            : RequireInt(left) % RequireInt(right),
                        BinaryOperatorKind.Eq => vm.ValuesEqual(left, right),
                        BinaryOperatorKind.Ne => !vm.ValuesEqual(left, right),
                        BinaryOperatorKind.Lt => RequireInt(left) < RequireInt(right),
                        BinaryOperatorKind.Gt => RequireInt(left) > RequireInt(right),
                        BinaryOperatorKind.Le => RequireInt(left) <= RequireInt(right),
                        BinaryOperatorKind.Ge => RequireInt(left) >= RequireInt(right),
                        BinaryOperatorKind.AndAnd => left is true && right is true,
                        BinaryOperatorKind.OrOr => left is true || right is true,
                        _ => throw new HelixRuntimeException("Operator wird im Debugger nicht unterstützt."),
                    };
                }

            case ParenthesizedExpressionSyntax paren:
                return EvaluateNode(paren.Inner, vm, frame);

            default:
                throw new HelixRuntimeException("Dieser Ausdruck wird im Debugger nicht unterstützt.");
        }
    }

    private static object? EvaluateIdentifier(string name, VirtualMachine vm, Frame frame)
    {
        if (name == "this")
        {
            if (frame.Method.IsStatic) throw new HelixRuntimeException("'this' ist in statischen Methoden nicht verfügbar.");
            return frame.Locals[0];
        }
        foreach (var entry in frame.Method.LocalNames)
        {
            if (entry.Name == name) return frame.Locals[entry.Slot];
        }
        throw new HelixRuntimeException($"Der Name '{name}' ist an dieser Stelle nicht sichtbar.");
    }

    private static object? EvaluateMember(object? receiver, string memberName, VirtualMachine vm)
    {
        switch (receiver)
        {
            case null:
                throw new HelixRuntimeException("Member-Zugriff auf null.");
            case HelixInstance instance:
                {
                    // Feld in der Vererbungskette suchen.
                    for (RuntimeType? t = instance.Type; t != null; t = t.Base)
                    {
                        var field = t.Fields.FirstOrDefault(f => f.Name == memberName);
                        if (field != null) return instance.Fields[field.Slot];
                    }
                    // Property über den getter.
                    for (RuntimeType? t = instance.Type; t != null; t = t.Base)
                    {
                        var prop = t.Properties.FirstOrDefault(p => p.Name == memberName);
                        if (prop?.Getter != null) return vm.ExecuteMethod(prop.Getter, new object?[] { instance });
                    }
                    throw new HelixRuntimeException($"'{instance.Type.FullName}' hat keinen Member '{memberName}'.");
                }
            case HelixArray array when memberName == "Length":
                return array.Length;
            case string text when memberName == "Length":
                return text.Length;
            default:
                throw new HelixRuntimeException($"Member '{memberName}' ist an dieser Stelle nicht verfügbar.");
        }
    }

    private static object? EvaluateCall(object? receiver, string methodName, object?[] args, VirtualMachine vm, Frame frame)
    {
        if (receiver is not HelixInstance instance)
            throw new HelixRuntimeException("Methodenaufrufe im Debugger brauchen ein Objekt als Empfänger.");

        for (RuntimeType? t = instance.Type; t != null; t = t.Base)
        {
            var method = t.Methods.FirstOrDefault(m =>
                m.Name == methodName && m.ParamTypeRefs.Length == args.Length && m.Code != null);
            if (method != null)
            {
                var fullArgs = new object?[args.Length + 1];
                fullArgs[0] = instance;
                Array.Copy(args, 0, fullArgs, 1, args.Length);
                return vm.ExecuteMethod(method, fullArgs);
            }
        }
        throw new HelixRuntimeException($"Methode '{methodName}' mit {args.Length} Argument(en) nicht gefunden.");
    }

    private static int RequireInt(object? value)
        => value is int i ? i : throw new HelixRuntimeException("Es wird ein int-Wert erwartet.");

    /// <summary>Debuggerechte Anzeige eines Werts (Strings in Anführungszeichen).</summary>
    public static string FormatValue(VirtualMachine vm, object? value)
    {
        switch (value)
        {
            case null: return "null";
            case string s: return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            case HelixArray array: return $"[{array.ElementTypeRef}[] mit {array.Length} Element(en)]";
            case HelixInstance instance: return vm.ToDisplayString(instance);
            case int i: return i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            case bool b: return b ? "true" : "false";
            default: return value.ToString() ?? "";
        }
    }
}
