using Helix.Common;
using Helix.Compiler;

namespace Helix.Tests;

/// <summary>
/// Unit-Tests für die Compiler-Bausteine: Lexer, Parser-Fehler, Binder-
/// Diagnosen, Archivformat-Roundtrip und Manifest-Serialisierung.
/// </summary>
public static class CompilerUnitTests
{
    public static void Register(List<(string Name, Func<bool> Test)> tests)
    {
        tests.Add(("Lexer: Tokenfolge", TestLexerTokens));
        tests.Add(("Lexer: Zahlen und Strings", TestLexerLiterals));
        tests.Add(("Parser: Syntaxfehler werden gemeldet", TestParserErrors));
        tests.Add(("Binder: Typfehler werden gemeldet", TestBinderErrors));
        tests.Add(("Binder: Override-Regeln", TestOverrideRules));
        tests.Add(("Typdatei: Roundtrip", TestTypeFileRoundtrip));
        tests.Add(("Manifest: JSON-Roundtrip", TestManifestRoundtrip));
        tests.Add(("Archiv: Schreiben und Lesen", TestArchiveRoundtrip));
    }

    private static List<HelixToken> Lex(string source)
    {
        var diag = new DiagnosticBag();
        var tokens = new HelixLexer(new SourceText("test.hx", source), diag).Tokenize();
        if (diag.HasErrors) throw new InvalidOperationException("Lexer-Fehler: " + string.Join("; ", diag.FormatAll()));
        return tokens;
    }

    private static bool TestLexerTokens()
    {
        var tokens = Lex("public class A { int x = 42; }");
        var kinds = tokens.Select(t => t.Kind).ToList();
        return Check("Tokenanzahl", kinds.Count == 11, kinds.Count.ToString())
            && Check("public", kinds[0] == HelixTokenKind.PublicKw)
            && Check("Bezeichner", kinds[2] == HelixTokenKind.Identifier)
            && Check("Zahl", kinds[7] == HelixTokenKind.IntLiteral && tokens[7].IntValue == 42)
            && Check("EOF", kinds[^1] == HelixTokenKind.EndOfFile);
    }

    private static bool TestLexerLiterals()
    {
        var tokens = Lex("0x1F \"a\\nb\" -12");
        return Check("Hex", tokens[0].Kind == HelixTokenKind.IntLiteral && tokens[0].IntValue == 31)
            && Check("String mit Escape", tokens[1].StringValue == "a\nb")
            && Check("Minus", tokens[2].Kind == HelixTokenKind.Minus)
            && Check("Zahl", tokens[3].IntValue == 12);
    }

    private static bool TestParserErrors()
    {
        var diag = new DiagnosticBag();
        _ = new HelixParser(new SourceText("test.hx", "class A { void M( { }"), diag).ParseCompilationUnit();
        if (!Check("Syntaxfehler erkannt", diag.HasErrors, "")) return false;

        var diag2 = new DiagnosticBag();
        var unit = new HelixParser(new SourceText("test.hx", "class A { }"), diag2).ParseCompilationUnit();
        return Check("Gültige Klasse geparst", !diag2.HasErrors && unit.Classes.Count == 1, "");
    }

    private static bool TestBinderErrors()
    {
        // int + bool ist kein gültiger Ausdruck.
        string source = """
            using System;
            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        int x = 1 + true;
                    }
                }
            }
            """;
        var (success, diag, _) = TestHost.Compile(source);
        if (!Check("Typfehler erkannt", !success, "")) return false;
        return Check("Fehlermeldung erwähnt int", diag.Items.Any(d => d.Message.Contains("'+'")), "");
    }

    private static bool TestOverrideRules()
    {
        // Überschatten ohne override muss fehlschlagen.
        string source = """
            namespace Demo
            {
                public class Basis
                {
                    public virtual string Text()
                    {
                        return "basis";
                    }
                }

                public class Ableitung : Basis
                {
                    public string Text()
                    {
                        return "ableitung";
                    }
                }

                public class Program
                {
                    public static void Main() { }
                }
            }
            """;
        var (success, diag, _) = TestHost.Compile(source);
        return Check("Überschatten ohne override erkannt", !success)
            && Check("Meldung erwähnt override", diag.Items.Any(d => d.Message.Contains("override")), "");
    }

    private static bool TestTypeFileRoundtrip()
    {
        var original = new TypeDefinition
        {
            FullName = "Demo.Test",
            Flags = TypeFlags.Public,
            BaseTypeRef = "System.Object",
        };
        original.Fields.Add(new FieldDefinition { Name = "zahl", TypeRef = "int", Flags = MemberFlags.Private });
        var method = new MethodDefinition
        {
            Name = ".ctor",
            ReturnTypeRef = "void",
            Flags = MemberFlags.Public,
            LocalCount = 1,
            MaxStack = 8,
            Code = new byte[] { (byte)HelixOpCode.Nop, (byte)HelixOpCode.Ret },
        };
        method.Lines.Add(new DebugLineEntry { IlOffset = 0, SourceFileIndex = 0, Line = 5 });
        method.SourceFiles.Add("src/Test.hx");
        original.Methods.Add(method);
        original.TypeRefs.Add("System.Object");
        original.Strings.Add("Hallo");

        using var ms = new MemoryStream();
        TypeFileWriter.Write(original, ms);
        ms.Position = 0;
        var loaded = TypeFileReader.Read(ms);

        return Check("Name", loaded.FullName == "Demo.Test")
            && Check("Flags", loaded.Flags == TypeFlags.Public)
            && Check("Felder", loaded.Fields.Count == 1 && loaded.Fields[0].Name == "zahl")
            && Check("Methoden", loaded.Methods.Count == 1)
            && Check("Bytecode", loaded.Methods[0].Code!.Length == 2)
            && Check("Zeilen", loaded.Methods[0].Lines.Count == 1 && loaded.Methods[0].Lines[0].Line == 5)
            && Check("Strings", loaded.Strings.Count == 1 && loaded.Strings[0] == "Hallo");
    }

    private static bool TestManifestRoundtrip()
    {
        var manifest = new ArchiveManifest
        {
            Name = "MeineApp",
            Version = "1.2.3",
            Kind = ArchiveKind.Library,
            EntryPoint = null,
            Compiler = "Test",
            IncludeSource = true,
        };
        var loaded = ManifestJson.Parse(ManifestJson.Write(manifest));
        return Check("Name", loaded.Name == "MeineApp")
            && Check("Version", loaded.Version == "1.2.3")
            && Check("Kind", loaded.Kind == ArchiveKind.Library)
            && Check("IncludeSource", loaded.IncludeSource);
    }

    private static bool TestArchiveRoundtrip()
    {
        var type = new TypeDefinition { FullName = "Demo.A", Flags = TypeFlags.Public };
        type.Methods.Add(new MethodDefinition { Name = ".ctor", ReturnTypeRef = "void", Flags = MemberFlags.Public });

        var writer = new ArchiveWriter(new ArchiveManifest
        {
            Name = "Runde",
            Kind = ArchiveKind.Application,
            EntryPoint = "Demo.A::Main",
        });
        writer.AddType(type);
        writer.AddSource("src/A.hx", "class A { }");

        using var ms = new MemoryStream();
        writer.WriteTo(ms);
        ms.Position = 0;

        var manifestBytes = new MemoryStream();
        // Manifest separat über den Reader prüfen:
        ms.Position = 0;
        using (var tempFile = new MemoryStream()) { }

        string tempPath = Path.Combine(Path.GetTempPath(), "helix-archive-test-" + Guid.NewGuid().ToString("N") + ".hxa");
        try
        {
            File.WriteAllBytes(tempPath, ms.ToArray());
            using var reader = new ArchiveReader(tempPath);
            return Check("Manifest-Name", reader.Manifest.Name == "Runde")
                && Check("Entry-Point", reader.Manifest.EntryPoint == "Demo.A::Main")
                && Check("Typnamen", reader.TypeNames.Count == 1 && reader.TypeNames[0] == "Demo.A")
                && Check("Typ laden", reader.TryReadType("Demo.A") != null)
                && Check("Quelle", reader.TryReadSource("src/A.hx") == "class A { }");
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    private static bool Check(string name, bool condition, string detail = "")
    {
        if (!condition) Console.WriteLine($"    ✗ {name} — {detail}");
        return condition;
    }
}
