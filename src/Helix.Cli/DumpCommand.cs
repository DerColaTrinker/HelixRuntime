using System.Text;
using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// "helix dump" – zeigt den Inhalt eines .hxa-Archivs: Manifest, Klassen,
/// Methoden, Referenztabellen und (optional) den disassemblierten Bytecode.
/// Nützlich zum Lernen („was generiert der Compiler eigentlich?") und zum
/// Fehlersuchen.
/// </summary>
public static class DumpCommand
{
    public static int Run(CliArguments args)
    {
        string? path = args.Positional.Count > 0 ? args.Positional[0] : null;
        if (path == null || !File.Exists(path))
        {
            Console.Error.WriteLine("Verwendung: helix dump <archiv.hxa> [--code]");
            return 2;
        }

        using var reader = new ArchiveReader(path);
        var manifest = reader.Manifest;

        Console.WriteLine($"Archiv:   {path}");
        Console.WriteLine($"Name:     {manifest.Name} {manifest.Version}");
        Console.WriteLine($"Typ:      {(manifest.Kind == ArchiveKind.Application ? "Anwendung" : "Bibliothek")}");
        if (manifest.EntryPoint != null) Console.WriteLine($"Eintritt: {manifest.EntryPoint}");
        Console.WriteLine($"Quellen:  {(manifest.IncludeSource ? "enthalten" : "nein")}");
        Console.WriteLine();

        foreach (string typeName in reader.TypeNames)
        {
            var type = reader.TryReadType(typeName);
            if (type == null) continue;

            Console.WriteLine($"  [Typverweise] {string.Join(", ", type.TypeRefs)}");
            Console.WriteLine($"  [MethodenRefs] {string.Join(" | ", type.MethodRefs.Select((r, i) =>
                $"{i}:{(r.TypeRefIndex < type.TypeRefs.Count ? type.TypeRefs[r.TypeRefIndex] : "?")}::{r.Name}({string.Join(",", r.ParamTypeRefIndices.Select(p => p < type.TypeRefs.Count ? type.TypeRefs[p] : "?"))}))"))}");
            Console.WriteLine($"  [FeldRefs] {string.Join(" | ", type.FieldRefs.Select((r, i) =>
                $"{i}:{(r.TypeRefIndex < type.TypeRefs.Count ? type.TypeRefs[r.TypeRefIndex] : "?")}::{r.Name}"))}");

            string flags = DescribeFlags(type.Flags);
            Console.WriteLine($"Klasse {type.FullName}{(flags.Length > 0 ? " [" + flags + "]" : "")}");
            if (type.BaseTypeRef.Length > 0) Console.WriteLine($"  basiert auf {type.BaseTypeRef}");
            if (type.InterfaceRefs.Count > 0)
                Console.WriteLine($"  implementiert {string.Join(", ", type.InterfaceRefs)}");

            foreach (var field in type.Fields)
            {
                string mods = field.Flags.HasFlag(MemberFlags.Static) ? "static " : "";
                string konst = field.Constant != null ? " = " + field.Constant : "";
                Console.WriteLine($"  Feld   {mods}{field.TypeRef} {field.Name}{konst}");
            }

            foreach (var prop in type.Properties)
            {
                Console.WriteLine($"  Prop   {prop.TypeRef} {prop.Name} (get={prop.GetterName}, set={prop.SetterName})");
            }

            foreach (var method in type.Methods)
            {
                string mods = DescribeMethodFlags(method.Flags);
                string pars = string.Join(", ", method.ParamTypeRefs);
                string body = method.Code == null ? " (ohne Rumpf)" : $" ({method.Code.Length} Bytes)";
                Console.WriteLine($"  Methode {mods}{method.ReturnTypeRef} {method.Name}({pars}){body}");

                if (args.HasFlag("code") && method.Code != null)
                {
                    DumpCode(method, type);
                }
            }
            Console.WriteLine();
        }

        return 0;
    }

    private static void DumpCode(MethodDefinition method, TypeDefinition type)
    {
        var code = method.Code!;
        int pc = 0;
        var lines = new List<string>();
        while (pc < code.Length)
        {
            int start = pc;
            var op = (HelixOpCode)code[pc++];
            int operandSize = HelixOpCodeInfo.OperandSize(op);
            string operand = "";
            if (operandSize == 4)
            {
                int value = code[pc] | (code[pc + 1] << 8) | (code[pc + 2] << 16) | (code[pc + 3] << 24);
                pc += 4;
                operand = DescribeOperand(op, value, type);
            }
            else if (operandSize == 2)
            {
                int value = code[pc] | (code[pc + 1] << 8);
                pc += 2;
                operand = value.ToString();
            }
            lines.Add($"    IL_{start:X4}: {op}{(operand.Length > 0 ? " " + operand : "")}");
        }
        foreach (string line in lines) Console.WriteLine(line);

        foreach (var exc in method.Exceptions)
        {
            string catchName = exc.CatchTypeRefIndex >= 0 && exc.CatchTypeRefIndex < type.TypeRefs.Count
                ? type.TypeRefs[exc.CatchTypeRefIndex]
                : (exc.CatchTypeRefIndex < 0 ? "(alles)" : "?");
            Console.WriteLine($"    try [{exc.TryStart}..{exc.TryEnd}) -> Handler @{exc.HandlerStart} (Stapeltiefe {exc.HandlerStackDepth}, fängt {catchName})");
        }
    }

    private static string DescribeOperand(HelixOpCode op, int value, TypeDefinition type)
    {
        return op switch
        {
            HelixOpCode.LdcI4 => value.ToString(),
            HelixOpCode.LdcStr => "\"" + (value >= 0 && value < type.Strings.Count ? type.Strings[value] : "?") + "\"",
            HelixOpCode.CallIntr => value >= 0 && value < type.Strings.Count ? type.Strings[value] : "?",
            HelixOpCode.NewArr or HelixOpCode.CastClass or HelixOpCode.IsInst
                => value >= 0 && value < type.TypeRefs.Count ? type.TypeRefs[value] : "?",
            HelixOpCode.NewObj or HelixOpCode.Call or HelixOpCode.CallVirt
                => DescribeMethodRef(value, type),
            HelixOpCode.LdFld or HelixOpCode.StFld or HelixOpCode.LdSFld or HelixOpCode.StSFld
                => DescribeFieldRef(value, type),
            HelixOpCode.Br or HelixOpCode.BrTrue or HelixOpCode.BrFalse => "IL_" + value.ToString("X4"),
            _ => value.ToString(),
        };
    }

    private static string DescribeMethodRef(int index, TypeDefinition type)
    {
        if (index < 0 || index >= type.MethodRefs.Count) return "?";
        var r = type.MethodRefs[index];
        var pars = string.Join(", ", r.ParamTypeRefIndices.Select(i => i < type.TypeRefs.Count ? type.TypeRefs[i] : "?"));
        string typeName = r.TypeRefIndex < type.TypeRefs.Count ? type.TypeRefs[r.TypeRefIndex] : "?";
        return $"{typeName}::{r.Name}({pars})";
    }

    private static string DescribeFieldRef(int index, TypeDefinition type)
    {
        if (index < 0 || index >= type.FieldRefs.Count) return "?";
        var r = type.FieldRefs[index];
        string typeName = r.TypeRefIndex < type.TypeRefs.Count ? type.TypeRefs[r.TypeRefIndex] : "?";
        return $"{typeName}::{r.Name}";
    }

    private static string DescribeFlags(TypeFlags flags)
    {
        var parts = new List<string>();
        if (flags.HasFlag(TypeFlags.Public)) parts.Add("public");
        if (flags.HasFlag(TypeFlags.Abstract)) parts.Add("abstract");
        if (flags.HasFlag(TypeFlags.Sealed)) parts.Add("sealed");
        if (flags.HasFlag(TypeFlags.Static)) parts.Add("static");
        return string.Join(", ", parts);
    }

    private static string DescribeMethodFlags(MemberFlags flags)
    {
        var parts = new List<string>();
        if (flags.HasFlag(MemberFlags.Public)) parts.Add("public");
        if (flags.HasFlag(MemberFlags.Private)) parts.Add("private");
        if (flags.HasFlag(MemberFlags.Protected)) parts.Add("protected");
        if (flags.HasFlag(MemberFlags.Static)) parts.Add("static");
        if (flags.HasFlag(MemberFlags.Virtual)) parts.Add("virtual");
        if (flags.HasFlag(MemberFlags.Abstract)) parts.Add("abstract");
        if (flags.HasFlag(MemberFlags.Override)) parts.Add("override");
        if (flags.HasFlag(MemberFlags.Extern)) parts.Add("extern");
        return string.Join(" ", parts);
    }
}
