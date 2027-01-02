using Helix.Cli;
using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Tests;

/// <summary>
/// End-to-End-Tests: HCS-Quelltext -> Compiler -> VM -> erwartete Ausgabe.
/// Jeder Test kompiliert ein kleines Programm und prüft die Ausgabe der VM.
/// </summary>
public static class EndToEndTests
{
    public static void Register(List<(string Name, Func<bool> Test)> tests)
    {
        tests.Add(("Hallo Welt", TestHelloWorld));
        tests.Add(("Klassen, Properties, Vererbung", TestClassesAndProperties));
        tests.Add(("Schleifen, Arrays, break/continue", TestLoopsAndArrays));
        tests.Add(("Ausnahmen (throw/catch)", TestExceptions));
        tests.Add(("Unbehandelte Ausnahme -> Trace + Exit-Code", TestUncaughtException));
        tests.Add(("List<T> (Collections)", TestArrayList));
        tests.Add(("String-Operationen", TestStrings));
        tests.Add(("Statisch, const, readonly, Math", TestStaticAndConst));
        tests.Add(("Main mit Argumenten", TestMainWithArgs));
        tests.Add(("is und Casts", TestCastsAndIs));
        tests.Add(("GC unter Last", TestGarbageCollection));
        tests.Add(("Exit-Codes (Main-Rückgabe, Environment.Exit)", TestExitCodes));
        tests.Add(("Indexer", TestIndexer));
        tests.Add(("Get-only Auto-Property ist schreibgeschützt", TestGetOnlyAutoProperty));
        tests.Add(("double und char", TestDoubleAndChar));
        tests.Add(("finally auf allen Pfaden", TestFinally));
        tests.Add(("do/while, switch, enum", TestDoWhileSwitchEnum));
        tests.Add(("Operator-Überladung", TestOperatorOverloading));
        tests.Add(("params und optionale Parameter", TestParamsAndOptional));
        tests.Add(("Interfaces und foreach", TestInterfacesAndForEach));
        tests.Add(("Generics (List<T>, Dictionary<K,V>)", TestGenerics));
        tests.Add(("Generische Interfaces (IEnumerable<T>)", TestGenericInterfaces));
        tests.Add(("StringBuilder, Join, CompareTo, Random, File IO", TestStringBuilderAndIO));
        tests.Add(("Wertetypen vs. Referenztypen + Array-Operationen", TestValueAndReferenceTypes));
        tests.Add(("Struct (immutable, Wert-Semantik)", TestStruct));
        tests.Add(("long, float, byte, DateTime", TestNewPrimitives));
        tests.Add(("String-Interpolation ($\"...\")", TestStringInterpolation));
        tests.Add(("Generische Methoden (Inferenz + explizit)", TestGenericMethods));
        tests.Add(("Delegates (Methoden als Werte)", TestDelegates));
        tests.Add(("BCL-Delegates (Action, Func)", TestBclDelegates));
        tests.Add(("System.Delegate Basisklasse (GetName/GetTarget)", TestSystemDelegateBaseClass));
        tests.Add(("Reflection (Packages inspizieren)", TestReflection));
        tests.Add(("Exception.StackTrace (Fangstelle)", TestExceptionStackTrace));
        tests.Add(("Bitweise Operatoren (& | ^ ~ << >>)", TestBitwiseOperators));
        tests.Add(("Stream-System (Memory/Text/Binary)", TestStreamSystem));
        tests.Add(("Span<T> (sichere Puffer-Sichten)", TestSpanViews));
        tests.Add(("///-Dokumentation + Attribute (Reflection)", TestDocComments));
        tests.Add(("helix doc: Index + Typ-Dateien", TestDocCommand));
        tests.Add(("BCL-Unit-Tests in HCS (bcl/Tests)", TestBclHcsTests));
        tests.Add(("Unit-Tests (test + Assert + Runner)", TestUnitTestSystem));
        tests.Add(("Normal-Build strippt test-Code", TestTestStripping));
        tests.Add(("Lambdas (=> Ausdruck/Block)", TestLambdas));
        tests.Add(("Capturing-Lambdas (Closures)", TestCapturingLambdas));
        tests.Add(("Closures in test-Methoden", TestClosuresInTests));
        tests.Add(("Erweiterungsmethoden (extension class)", TestExtensionClasses));
        tests.Add(("LINQ-Erweiterungen (System.Linq)", TestLinqExtensions));
        tests.Add(("LINQ: OrderBy/ThenBy + Mengen-Operationen", TestLinqSortAndSets));
        tests.Add(("Expression-Bäume (Expression<T>)", TestExpressionTrees));
        tests.Add(("Expression.Compile() (Baum -> Delegat)", TestExpressionCompile));
        tests.Add(("var und ?-Nullable", TestVarAndNullable));
        tests.Add(("out/ref-Parameter", TestOutRefParameters));
        tests.Add(("[Ignore] überspringt Tests", TestIgnoreAttribute));
        tests.Add(("test-Modifikator + Mocks + AssertCollection", TestTestModifierUndMocks));
        tests.Add(("[Timeout] bricht hängende Tests ab", TestTestTimeout));
        tests.Add(("FileStream + using-Blöcke", TestFileStreamAndUsing));
        tests.Add(("TimeSpan + DateTime-Arithmetik + Path", TestTimeSpanUndPath));
        tests.Add(("Primitive-Aliase (Int32, Double, String, …)", TestPrimitiveAliases));
        tests.Add(("JSON (JsonReader/JsonWriter)", TestJsonReaderWriter));
        tests.Add(("TcpClient (Verbindung zum C#-Server)", TestTcpClient));
        tests.Add(("TcpListener (HCS-Server + C#-Client)", TestTcpListener));
        tests.Add(("HttpClient (GET/chunked/POST)", TestHttpClient));
        tests.Add(("Restposten: Stack/Queue/HashSet/Sort", TestStackQueueHashSort));
        tests.Add(("Restposten: Pad/Reverse/Stopwatch/Struct-Equality", TestRestpostenExtras));
        tests.Add(("Process.Start (externes Programm)", TestProcessStart));
        tests.Add(("Test-Runner --filter", TestRunnerFilter));
        tests.Add(("Bytecode-Verifikation + helix add", TestBytecodeVerification));
        tests.Add(("[Repeat] + [SkipOnOs]", TestRepeatSkipOnOs));
        tests.Add(("Zugriffsfehler werden erkannt", TestAccessError));
    }

    private static bool TestHelloWorld()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("Hallo, Helix!");
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == "Hallo, Helix!\n", "war: '" + outText + "'");
    }

    private static bool TestClassesAndProperties()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Animal
                {
                    private string name;

                    public Animal(string name)
                    {
                        this.name = name;
                    }

                    // Auto-Property (mit writeAccess von outer).
                    public int Alter { get; set; }

                    public string Name
                    {
                        get { return this.name; }
                    }

                    public virtual string Sound()
                    {
                        return "...";
                    }

                    public override string ToString()
                    {
                        return this.Name + " sagt " + this.Sound();
                    }
                }

                public class Dog : Animal
                {
                    public Dog(string name) : base(name)
                    {
                    }

                    public override string Sound()
                    {
                        return "Wuff";
                    }

                    public string StelleFest()
                    {
                        return base.Sound();
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Animal t = new Animal("Cat");
                        Dog h = new Dog("Bello");
                        t.Alter = 3;
                        Console.WriteLine(t.Alter);
                        Console.WriteLine(t.ToString());
                        Console.WriteLine(h.ToString());
                        Console.WriteLine(h);
                        Console.WriteLine(h.StelleFest());
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\nCat sagt ...\nBello sagt Wuff\nBello sagt Wuff\n...\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestLoopsAndArrays()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        int[] numbers = new int[] { 5, 3, 8, 1 };
                        int summe = 0;
                        for (int i = 0; i < numbers.Length; i = i + 1)
                        {
                            summe = summe + numbers[i];
                        }
                        Console.WriteLine(summe);

                        int n = 0;
                        while (true)
                        {
                            n = n + 1;
                            if (n == 3) { continue; }
                            if (n > 6) { break; }
                            Console.WriteLine(n);
                        }

                        string[] woerter = new string[2];
                        woerter[0] = "a";
                        woerter[1] = "b";
                        Console.WriteLine(woerter.Length + woerter[0] + woerter[1]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "17\n1\n2\n4\n5\n6\n2ab\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestExceptions()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class MyError : Exception
                {
                    public MyError(string nachricht) : base(nachricht)
                    {
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        try
                        {
                            throw new MyError("etwas ist passiert");
                        }
                        catch (MyError f)
                        {
                            Console.WriteLine("Gefangen: " + f.Message);
                        }

                        try
                        {
                            int x = 10;
                            int y = 0;
                            Console.WriteLine(x / y);
                        }
                        catch (DivideByZeroException)
                        {
                            Console.WriteLine("Division durch 0 abgefangen");
                        }

                        try
                        {
                            string s = null;
                            Console.WriteLine(s.Length);
                        }
                        catch (NullReferenceException)
                        {
                            Console.WriteLine("null abgefangen");
                        }

                        try
                        {
                            object o = "Text";
                            int number = (int)o;
                        }
                        catch (InvalidCastException)
                        {
                            Console.WriteLine("Cast abgefangen");
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Gefangen: etwas ist passiert\nDivision durch 0 abgefangen\nnull abgefangen\nCast abgefangen\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestUncaughtException()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("vorher");
                        throw new Exception("boom");
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        return Check("Exit-Code 1", exit == 1, "war: " + exit)
            && Check("Ausgabe vor dem Fehler", outText == "vorher\n", "war: '" + outText + "'")
            && Check("Trace enthält Typ", errText.Contains("Unbehandelte Ausnahme: System.Exception: boom"), errText)
            && Check("Trace enthält Main", errText.Contains("Demo.Program::Main"), errText);
    }

    private static bool TestArrayList()
    {
        // Listengrundlagen über die generische Liste (typsicher).
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        List<string> list = new List<string>();
                        list.Add("a");
                        list.Add("b");
                        list.Add("c");
                        Console.WriteLine(list.Count);
                        Console.WriteLine(list[1]);
                        list[1] = "B";
                        Console.WriteLine(list[1]);
                        Console.WriteLine(list.Contains("c"));
                        Console.WriteLine(list.Contains("z"));
                        list.RemoveAt(0);
                        Console.WriteLine(list.Count);
                        Console.WriteLine(list[0]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\nb\nB\ntrue\nfalse\n2\nB\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestStrings()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        string s = "Hallo Helix";
                        Console.WriteLine(s.Length);
                        Console.WriteLine(s.Substring(6));
                        Console.WriteLine(s.Substring(0, 5));
                        Console.WriteLine(s.ToUpper());
                        Console.WriteLine(s.ToLower());
                        Console.WriteLine(s.Contains("Helix"));
                        Console.WriteLine(s.IndexOf("Helix"));
                        Console.WriteLine(s.Replace("Helix", "Welt"));
                        Console.WriteLine(s.StartsWith("Hal"));
                        Console.WriteLine(s.EndsWith("z"));
                        Console.WriteLine(s.Trim());

                        string[] teile = s.Split(" ");
                        Console.WriteLine(teile.Length);
                        Console.WriteLine(teile[1]);

                        int number = int.Parse("42");
                        Console.WriteLine(number + 1);

                        Console.WriteLine("Zahl: " + 7 + " bool: " + true + " null: " + null);
                        Console.WriteLine(String.IsNullOrEmpty(""));
                        Console.WriteLine(String.IsNullOrEmpty("x"));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "11\nHelix\nHallo\nHALLO HELIX\nhallo helix\ntrue\n6\nHallo Welt\ntrue\nfalse\nHallo Helix\n2\nHelix\n43\nZahl: 7 bool: true null: \ntrue\nfalse\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestStaticAndConst()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Counter
                {
                    public static int Instances = 0;
                    public const int Max = 100;
                    public readonly string name;

                    public Counter(string name)
                    {
                        this.name = name;
                        Instances = Instances + 1;
                    }
                }

                public static class Helper
                {
                    public static int DoubleValue(int x)
                    {
                        return x * 2;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        new Counter("a");
                        new Counter("b");
                        Console.WriteLine(Counter.Instances);
                        Console.WriteLine(Counter.Max);
                        Console.WriteLine(Helper.DoubleValue(21));
                        Console.WriteLine(Math.Abs(-5));
                        Console.WriteLine(Math.Min(3, 7));
                        Console.WriteLine(Math.Max(3, 7));
                        Console.WriteLine(Convert.ToString(99) + "!");
                        Console.WriteLine(Convert.ToInt32("17") + 1);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "2\n100\n42\n5\n3\n7\n99!\n18\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestMainWithArgs()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main(string[] args)
                    {
                        Console.WriteLine(args.Length);
                        for (int i = 0; i < args.Length; i = i + 1)
                        {
                            Console.WriteLine(args[i]);
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, _) = TestHost.Run(archive!, new[] { "eins", "zwei" });
        string expected = "2\neins\nzwei\n";
        return Check("Exit-Code 0", exit == 0)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestCastsAndIs()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Animal
                {
                    public virtual string Name()
                    {
                        return "Animal";
                    }
                }

                public class Cat : Animal
                {
                    public override string Name()
                    {
                        return "Cat";
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        object o = new Cat();
                        Console.WriteLine(o is Animal);
                        Console.WriteLine(o is Cat);
                        Console.WriteLine(o is string);

                        if (o is Cat)
                        {
                            Cat k = (Cat)o;
                            Console.WriteLine(k.Name());
                        }

                        object text = "Hallo";
                        string s = (string)text;
                        Console.WriteLine(s);

                        try
                        {
                            Animal t = new Animal();
                            Cat k2 = (Cat)t;
                        }
                        catch (InvalidCastException)
                        {
                            Console.WriteLine("ungültiger Cast");
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\ntrue\nfalse\nCat\nHallo\nungültiger Cast\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestGarbageCollection()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Cargo
                {
                    private int value;
                    private string text;

                    public Cargo(int value)
                    {
                        this.value = value;
                        this.text = "Cargo " + value;
                    }

                    public int GetWert()
                    {
                        return this.value;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Viele Objects erzeugen und wieder verwerfen – zwingt den
                        // Mark-and-Sweep-GC mehrfach zum Arbeiten.
                        for (int i = 0; i < 20000; i = i + 1)
                        {
                            Cargo b = new Cargo(i);
                        }

                        GC.Collect();
                        GC.Collect();

                        // Ein behaltenes ObjectInfo muss den GC überleben.
                        Cargo behalten = new Cargo(12345);
                        for (int i = 0; i < 5000; i = i + 1)
                        {
                            Cargo b = new Cargo(i);
                        }
                        GC.Collect();
                        Console.WriteLine("fertig " + behalten.GetWert());
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == "fertig 12345\n", "war: '" + outText + "'")
            && Check("Keine Fehler auf stderr", errText.Length == 0, errText);
    }

    private static bool TestExitCodes()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static int Main()
                    {
                        return 7;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, _, _) = TestHost.Run(archive!);
        if (exit != 7) return Fail("Main-Rückgabe als Exit-Code", exit.ToString());

        string source2 = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("beende jetzt");
                        Environment.Exit(3);
                        Console.WriteLine("kommt nicht mehr");
                    }
                }
            }
            """;
        var (success2, diag2, archive2) = TestHost.Compile(source2);
        if (!success2) return Fail("Kompilierung fehlgeschlagen", diag2);
        var (exit2, outText2, _) = TestHost.Run(archive2!);
        return Check("Environment.Exit-Code", exit2 == 3, exit2.ToString())
            && Check("Ausgabe bis Exit", outText2 == "beende jetzt\n", outText2);
    }

    private static bool TestIndexer()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Folder
                {
                    private object[] data = new object[4];

                    public object this[int index]
                    {
                        get { return this.data[index]; }
                        set { this.data[index] = value; }
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Folder m = new Folder();
                        m[0] = "nulltes";
                        m[1] = 42;
                        Console.WriteLine(m[0]);
                        Console.WriteLine(m[1]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "nulltes\n42\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestGetOnlyAutoProperty()
    {
        // 1) Schreibzugriff von outer -> Fehler ("schreibgeschützt").
        var (ok1, diag1, _) = TestHost.Compile("""
            using System;

            namespace Demo
            {
                public class Person
                {
                    public string Name { get; }
                    public Person(string name) { this.Name = name; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Person p = new Person("Anna");
                        Console.WriteLine(p.Name);
                        p.Name = "X";
                    }
                }
            }
            """);
        if (!Check("Schreibzugriff abgelehnt", !ok1, "")) return false;
        if (!Check("ShowMessage erwähnt schreibgeschützt", diag1.Items.Any(d => d.Message.Contains("schreibgeschützt")), "")) return false;

        // 2) Zuweisung im Konstruktor + Lesen -> läuft.
        var (ok2, diag2, archive2) = TestHost.Compile("""
            using System;

            namespace Demo
            {
                public class Person
                {
                    public string Name { get; }
                    public Person(string name) { this.Name = name; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Person p = new Person("Anna");
                        Console.WriteLine(p.Name);
                    }
                }
            }
            """);
        if (!Check("Konstruktor-Zuweisung erlaubt", ok2, string.Join("\n", diag2.FormatAll()))) return false;
        var (exit, outText, errText) = TestHost.Run(archive2!);
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Wert gelesen", outText == "Anna\n", outText);
    }

    private static bool TestDoubleAndChar()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        double d = 2.5;
                        double e = d * 2 + 1;
                        Console.WriteLine(e);
                        Console.WriteLine(Math.Sqrt(16.0));
                        Console.WriteLine(Math.Floor(3.7));
                        Console.WriteLine(Math.Pow(2.0, 10.0));
                        Console.WriteLine(d < 3.0);
                        Console.WriteLine(d / 0.0 > 1000000.0);

                        string s = "Helix";
                        char c = s[0];
                        Console.WriteLine(c);
                        Console.WriteLine(c == 'H');
                        Console.WriteLine(c - 'A');
                        Console.WriteLine(char.IsDigit('7'));
                        Console.WriteLine(char.IsDigit('x'));

                        int[] numbers = new int[] { 3, 1, 2 };
                        numbers[0] += 10;
                        Console.WriteLine(numbers[0]);

                        double dd = 1.5;
                        dd++;
                        Console.WriteLine(dd);

                        int i = 7;
                        i += 3;
                        Console.WriteLine(i);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "6\n4\n3\n1024\ntrue\ntrue\nH\ntrue\n7\ntrue\nfalse\n13\n2.5\n10\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestFinally()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Trail
                {
                    public static string Text = "";
                }

                public class Program
                {
                    public static void Normal()
                    {
                        try { Trail.Text = Trail.Text + "A"; }
                        finally { Trail.Text = Trail.Text + "B"; }
                        Trail.Text = Trail.Text + "C";
                    }

                    public static int MitReturn()
                    {
                        try { return 1; }
                        finally { Trail.Text = Trail.Text + "R"; }
                    }

                    public static void withException()
                    {
                        try { throw new Exception("boom"); }
                        finally { Trail.Text = Trail.Text + "F"; }
                    }

                    public static void MitBreak()
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            try { if (i == 1) { break; } }
                            finally { Trail.Text = Trail.Text + "S" + i; }
                        }
                    }

                    public static void Main()
                    {
                        Normal();
                        Console.WriteLine(Trail.Text);
                        Trail.Text = "";
                        Console.WriteLine(MitReturn());
                        Console.WriteLine(Trail.Text);
                        Trail.Text = "";
                        try { withException(); }
                        catch (Exception f) { Console.WriteLine(f.Message); }
                        Console.WriteLine(Trail.Text);
                        MitBreak();
                        Console.WriteLine(Trail.Text);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "ABC\n1\nR\nboom\nF\nFS0S1\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestDoWhileSwitchEnum()
    {
        string source = """
            using System;

            namespace Demo
            {
                public enum Color
                {
                    Red,
                    Green = 5,
                    Blue
                }

                public class Program
                {
                    public static void Main()
                    {
                        int n = 0;
                        do { n++; } while (n < 3);
                        Console.WriteLine(n);

                        for (int i = 0; i < 4; i++)
                        {
                            switch (i)
                            {
                                case 0:
                                    Console.WriteLine("null");
                                    break;
                                case 1:
                                case 2:
                                    Console.WriteLine("eins oder zwei");
                                    break;
                                default:
                                    Console.WriteLine("viele");
                                    break;
                            }
                        }

                        string s = "hallo";
                        switch (s)
                        {
                            case "tschüss":
                                Console.WriteLine("nein");
                                break;
                            case "hallo":
                                Console.WriteLine("ja");
                                break;
                        }

                        Color f = Color.Green;
                        Console.WriteLine((int)f);
                        Console.WriteLine(f == Color.Green);
                        f = (Color)6;
                        switch (f)
                        {
                            case Color.Red:
                                Console.WriteLine("rot");
                                break;
                            case Color.Blue:
                                Console.WriteLine("blau");
                                break;
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\nnull\neins oder zwei\neins oder zwei\nviele\nja\n5\ntrue\nblau\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestOperatorOverloading()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Vector
                {
                    public int X { get; set; }
                    public int Y { get; set; }

                    public Vector(int x, int y)
                    {
                        this.X = x;
                        this.Y = y;
                    }

                    public static Vector operator +(Vector a, Vector b)
                    {
                        return new Vector(a.X + b.X, a.Y + b.Y);
                    }

                    public static bool operator ==(Vector a, Vector b)
                    {
                        return a.X == b.X && a.Y == b.Y;
                    }

                    public static bool operator !=(Vector a, Vector b)
                    {
                        return !(a == b);
                    }

                    public override string ToString()
                    {
                        return "(" + this.X + ", " + this.Y + ")";
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Vector a = new Vector(1, 2);
                        Vector b = new Vector(10, 20);
                        Vector c = a + b;
                        Console.WriteLine(c);
                        Console.WriteLine(a == b);
                        Console.WriteLine(a == new Vector(1, 2));
                        Console.WriteLine(a != b);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "(11, 22)\nfalse\ntrue\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestParamsAndOptional()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Calculator
                {
                    public static int Summe(params int[] values)
                    {
                        int summe = 0;
                        for (int i = 0; i < values.Length; i++)
                        {
                            summe = summe + values[i];
                        }
                        return summe;
                    }

                    public static string Greet(string name, string greeting = "Hallo", bool withGreeting = false)
                    {
                        string text = greeting + ", " + name + "!";
                        if (withGreeting) { text = text + "!!!"; }
                        return text;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine(Calculator.Summe());
                        Console.WriteLine(Calculator.Summe(1, 2, 3));
                        Console.WriteLine(Calculator.Summe(10, 20, 30, 40));
                        Console.WriteLine(Calculator.Greet("Anna"));
                        Console.WriteLine(Calculator.Greet("Ben", "Hi"));
                        Console.WriteLine(Calculator.Greet("Cleo", "Hola", true));

                        List<int> list = new List<int>();
                        list.Add(5);
                        list[0] += 100;
                        Console.WriteLine(list[0]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "0\n6\n100\nHallo, Anna!\nHi, Ben!\nHola, Cleo!!!!\n105\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestInterfacesAndForEach()
    {
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public interface IMovable
                {
                    string Move();
                }

                public class Car : IMovable
                {
                    public string Move() { return "wrum"; }
                }

                public class Ship : IMovable
                {
                    public string Move() { return "tör"; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        IMovable b = new Car();
                        Console.WriteLine(b.Move());
                        b = new Ship();
                        Console.WriteLine(b.Move());
                        Console.WriteLine(b is IMovable);
                        Console.WriteLine(b is Car);

                        // Typsicher: List<IMovable> nimmt beide Implementierungen.
                        List<IMovable> list = new List<IMovable>();
                        list.Add(new Car());
                        list.Add(new Ship());
                        foreach (IMovable vehicle in list)
                        {
                            Console.WriteLine(vehicle.Move());
                        }

                        int[] numbers = new int[] { 10, 20, 30 };
                        foreach (int z in numbers)
                        {
                            Console.WriteLine(z);
                        }

                        foreach (int z in numbers)
                        {
                            if (z == 20) { continue; }
                            if (z == 30) { break; }
                            Console.WriteLine("z=" + z);
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "wrum\ntör\ntrue\nfalse\nwrum\ntör\n10\n20\n30\nz=10\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestGenerics()
    {
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Person
                {
                    public string Name { get; set; }
                    public Person(string name) { this.Name = name; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        List<int> numbers = new List<int>();
                        numbers.Add(10);
                        numbers.Add(20);
                        numbers.Add(30);
                        Console.WriteLine(numbers.Count);
                        Console.WriteLine(numbers[1]);
                        numbers[1] = 25;
                        Console.WriteLine(numbers[1]);
                        Console.WriteLine(numbers.Contains(30));
                        foreach (int z in numbers)
                        {
                            Console.WriteLine(z);
                        }

                        List<string> words = new List<string>();
                        words.Add("Hallo");
                        words.Add("Helix");
                        foreach (string w in words)
                        {
                            Console.WriteLine(w);
                        }

                        List<Person> people = new List<Person>();
                        people.Add(new Person("Anna"));
                        people.Add(new Person("Ben"));
                        foreach (Person p in people)
                        {
                            Console.WriteLine(p.Name);
                        }

                        Dictionary<string, int> alter = new Dictionary<string, int>();
                        alter.Add("Anna", 30);
                        alter.Add("Ben", 25);
                        Console.WriteLine(alter.Count);
                        Console.WriteLine(alter["Anna"]);
                        alter["Anna"] = 31;
                        Console.WriteLine(alter["Anna"]);
                        Console.WriteLine(alter.ContainsKey("Ben"));
                        Console.WriteLine(alter.ContainsKey("Cleo"));
                        alter.Remove("Ben");
                        Console.WriteLine(alter.Count);

                        Dictionary<int, string> areaCodes = new Dictionary<int, string>();
                        areaCodes.Add(30, "Wien");
                        areaCodes.Add(89, "München");
                        Console.WriteLine(areaCodes[89]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\n20\n25\ntrue\n10\n25\n30\nHallo\nHelix\nAnna\nBen\n2\n30\n31\ntrue\nfalse\n1\nMünchen\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestGenericInterfaces()
    {
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // List<T> implementiert IEnumerable<T>.
                        List<int> numbers = new List<int>();
                        numbers.Add(1);
                        numbers.Add(2);
                        numbers.Add(3);

                        // Über das Interface nutzen (virtueller Call).
                        System.Collections.IEnumerable<int> enumerable = numbers;
                        System.Collections.IEnumerator<int> enumerator = enumerable.GetEnumerator();
                        while (enumerator.MoveNext())
                        {
                            Console.WriteLine(enumerator.Current);
                        }

                        // foreach nutzt die generische Version automatisch.
                        foreach (int z in numbers)
                        {
                            Console.WriteLine("f:" + z);
                        }

                        // Generic interface als parameterType.
                        Console.WriteLine(Counte(numbers));
                    }

                    public static int Counte(System.Collections.IEnumerable<int> source)
                    {
                        int count = 0;
                        foreach (int item in source)
                        {
                            count++;
                        }
                        return count;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "1\n2\n3\nf:1\nf:2\nf:3\n3\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestStringBuilderAndIO()
    {
        string source = """
            using System;
            using System.IO;
            using System.Text;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // StringBuilder
                        StringBuilder sb = new StringBuilder();
                        sb.Append("Hallo");
                        sb.Append(", ");
                        sb.Append("Welt");
                        sb.AppendLine("!");
                        sb.Append("Zahl: ").Append(42).AppendLine();
                        Console.Write(sb.ToString());

                        // String.Join + CompareTo
                        string[] teile = new string[] { "a", "b", "c" };
                        Console.WriteLine(String.Join("-", teile));
                        Console.WriteLine("abc".CompareTo("abd"));
                        Console.WriteLine("abc".CompareTo("abc"));

                        // Random (Bereich prüfen)
                        int random = Random.NextMax(100);
                        Console.WriteLine(random >= 0 && random < 100);

                        // File IO
                        string path = "/tmp/helix_test_output.txt";
                        File.WriteAllText(path, "eins\nzwei");
                        Console.WriteLine(File.Exists(path));
                        string inhalt = File.ReadAllText(path);
                        Console.WriteLine(inhalt == "eins\nzwei");
                        string[] lines = File.ReadAllLines(path);
                        Console.WriteLine(lines.Length);
                        Console.WriteLine(lines[0]);
                        File.Delete(path);
                        Console.WriteLine(File.Exists(path));

                        // Directory
                        Directory.CreateDirectory("/tmp/helix_dir_test");
                        Console.WriteLine(Directory.Exists("/tmp/helix_dir_test"));
                        Directory.Delete("/tmp/helix_dir_test");
                        Console.WriteLine(Directory.Exists("/tmp/helix_dir_test"));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Hallo, Welt!\nZahl: 42\na-b-c\n-1\n0\ntrue\ntrue\ntrue\n2\neins\nfalse\ntrue\nfalse\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestValueAndReferenceTypes()
    {
        string source = """
            using System;

            namespace Demo
            {
                public enum Color { Red, Green, Blue }

                public class Program
                {
                    public static void Main()
                    {
                        // valueType: Zuweisung copied
                        int a = 42;
                        int b = a;
                        b = 100;
                        Console.WriteLine(a);

                        // Referenztyp: Zuweisung teilt
                        int[] arr1 = new int[] { 1, 2, 3 };
                        int[] arr2 = arr1;
                        arr2[0] = 99;
                        Console.WriteLine(arr1[0]);

                        // string ist Referenztyp (kann null sein)
                        string s = null;
                        Console.WriteLine(s == null);

                        // Boolean.ToString + Parse
                        bool aktiv = true;
                        Console.WriteLine(aktiv.ToString());
                        Console.WriteLine(bool.Parse("false"));

                        // Array-Operationen
                        int[] numbers = new int[] { 5, 3, 8, 1, 9 };
                        Array.Sort(numbers);
                        Console.WriteLine(numbers[0]);
                        Console.WriteLine(numbers[4]);
                        Console.WriteLine(Array.IndexOf(numbers, 8));
                        Array.Reverse(numbers);
                        Console.WriteLine(numbers[0]);

                        string[] names = new string[] { "Cleo", "Anna", "Ben" };
                        Array.Sort(names);
                        Console.WriteLine(names[0]);
                        Array.Reverse(names);
                        Console.WriteLine(names[0]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "42\n99\ntrue\ntrue\nfalse\n1\n9\n3\n9\nAnna\nCleo\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestStruct()
    {
        string source = """
            using System;

            namespace Demo
            {
                public struct Point
                {
                    public int X { get; }
                    public int Y { get; }

                    public Point(int x, int y)
                    {
                        this.X = x;
                        this.Y = y;
                    }

                    public static Point operator +(Point a, Point b)
                    {
                        return new Point(a.X + b.X, a.Y + b.Y);
                    }

                    public static bool operator ==(Point a, Point b)
                    {
                        return a.X == b.X && a.Y == b.Y;
                    }

                    public static bool operator !=(Point a, Point b)
                    {
                        return !(a == b);
                    }

                    public override string ToString()
                    {
                        return "(" + this.X + ", " + this.Y + ")";
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Wert-Semantik: unveränderlich
                        Point a = new Point(1, 2);
                        Point b = new Point(1, 2);

                        // Operator-Überladung
                        Point c = a + b;
                        Console.WriteLine(c.ToString());

                        // Wert-Gleichheit (über Operator)
                        Console.WriteLine(a == b);
                        Console.WriteLine(a == c);

                        // is ValueType
                        Console.WriteLine(a is ValueType);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "(2, 4)\ntrue\nfalse\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestNewPrimitives()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // long
                        long gross = 9000000000L;
                        long summe = gross + 1;
                        Console.WriteLine(summe);
                        Console.WriteLine(gross > 100);
                        long vonInt = 42;
                        Console.WriteLine(vonInt);

                        // byte
                        byte klein = 200;
                        byte nochKleiner = 100;
                        int differenz = klein - nochKleiner;
                        Console.WriteLine(differenz);

                        // float (Alias für double in v1)
                        float f = 3.14;
                        Console.WriteLine(f);

                        // DateTime
                        DateTime jetzt = DateTime.Now();
                        string date = jetzt.ToDateString();
                        Console.WriteLine(date.Length == 10);
                        Console.WriteLine(jetzt.ToTimeString().Length == 8);

                        // DateOnly
                        DateOnly d = DateOnly.Now();
                        Console.WriteLine(d.ToString().Length == 10);

                        // TimeOnly
                        TimeOnly t = TimeOnly.Now();
                        Console.WriteLine(t.ToString().Length == 8);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "9000000001\ntrue\n42\n100\n3.14\ntrue\ntrue\ntrue\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestStringInterpolation()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        string name = "Welt";
                        int alter = 42;
                        double pi = 3.14;

                        // Einfache Interpolation
                        Console.WriteLine($"Hallo {name}!");

                        // Mehrere Löcher
                        Console.WriteLine($"{name} ist {alter}");

                        // Ausdrücke in Löchern
                        Console.WriteLine($"Summe: {1 + 2 + 3}");

                        // methodCalls
                        Console.WriteLine($"Groß: {name.ToUpper()}");

                        // Escapes: {{ }} und \n
                        Console.WriteLine($"Klammern: {{name}}");
                        Console.WriteLine($"Zeile1\nZeile2: {alter}");

                        // bool und char
                        bool aktiv = true;
                        char character = 'X';
                        Console.WriteLine($"Aktiv: {aktiv}, Zeichen: {character}");

                        // Leerer interpolierter String
                        Console.WriteLine($"Leer: [{$""}]");
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Hallo Welt!\nWelt ist 42\nSumme: 6\nGroß: WELT\nKlammern: {name}\nZeile1\nZeile2: 42\nAktiv: true, Zeichen: X\nLeer: []\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestGenericMethods()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Tools
                {
                    // Inferenz: T wird aus den Argumenten abgeleitet.
                    public static T Max<T>(T a, T b)
                    {
                        return a > b ? a : b;
                    }

                    // Mehrere typeParameter.
                    public static string Paar<T, U>(T a, U b)
                    {
                        return "(" + a + ", " + b + ")";
                    }

                    // T in lokaler Variable + ToString (dynamic).
                    public static string Describe<T>(T value)
                    {
                        string s = value.ToString();
                        return s;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Inferenz: int, double, string
                        Console.WriteLine(Tools.Max(3, 7));
                        Console.WriteLine(Tools.Max(2.5, 1.5));
                        Console.WriteLine(Tools.Max("Apfel", "Banane"));

                        // Explizite typeArguments
                        Console.WriteLine(Tools.Max<int>(10, 20));

                        // Mehrere typeParameter
                        Console.WriteLine(Tools.Paar(1, "zwei"));

                        // ToString auf typeParameter-Wert
                        Console.WriteLine(Tools.Describe(99));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "7\n2.5\nBanane\n20\n(1, zwei)\n99\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestDelegates()
    {
        string source = """
            using System;

            namespace Demo
            {
                public delegate int Calculator(int a, int b);

                public class Tools
                {
                    public static int Add(int a, int b) { return a + b; }
                    public static int Multiply(int a, int b) { return a * b; }
                    public int Subtract(int a, int b) { return a - b; }
                }

                public class Program
                {
                    // Delegat als Parameter (Callback).
                    public static int Apply(Calculator r, int a, int b)
                    {
                        return r(a, b);
                    }

                    public static void Main()
                    {
                        // methodGroup -> Delegat (statisch)
                        Calculator add = Tools.Add;
                        Console.WriteLine(add(2, 3));

                        // Delegat als Argument (Callback)
                        Console.WriteLine(Apply(add, 10, 20));
                        Console.WriteLine(Apply(Tools.Multiply, 6, 7));

                        // instanceMethod als Delegat (Empfänger wird festgehalten)
                        Tools w = new Tools();
                        Calculator sub = w.Subtract;
                        Console.WriteLine(sub(10, 4));

                        // null-Prüfung
                        Calculator leer = null;
                        Console.WriteLine(leer == null);

                        // Delegat im Array
                        Calculator[] list = new Calculator[] { Tools.Add, Tools.Multiply };
                        Console.WriteLine(list[0](7, 1));
                        Console.WriteLine(list[1](7, 1));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "5\n30\n42\n6\ntrue\n8\n7\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestBclDelegates()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class App
                {
                    public static void ShowMessage()
                    {
                        Console.WriteLine("Hallo");
                    }

                    public static void Print(string text)
                    {
                        Console.WriteLine("Ausgabe: " + text);
                    }

                    public static int DoubleValue(int x)
                    {
                        return x * 2;
                    }

                    // Callbacks mit BCL-Delegates
                    public static void RunAction(Action aktion)
                    {
                        aktion();
                    }

                    public static void ForEachOf(List<string> list, Action<string> aktion)
                    {
                        for (int i = 0; i < list.Count; i++)
                        {
                            aktion(list[i]);
                        }
                    }

                    public static List<int> MapAll(List<int> source, Func<int, int> funktion)
                    {
                        List<int> target = new List<int>();
                        for (int i = 0; i < source.Count; i++)
                        {
                            target.Add(funktion(source[i]));
                        }
                        return target;
                    }

                    public static void Main()
                    {
                        // Action (nicht generisch)
                        Action message = App.ShowMessage;
                        message();

                        // Action<T> (generisch)
                        Action<string> drucke = App.Print;
                        drucke("generisch");

                        // Func<T, TResult>
                        Func<int, int> verdoppeln = App.DoubleValue;
                        Console.WriteLine(verdoppeln(21));

                        // Callback
                        RunAction(message);

                        // Action<string> ueber Liste
                        List<string> names = new List<string>();
                        names.Add("Anna");
                        names.Add("Ben");
                        ForEachOf(names, App.Print);

                        // Func<int, int> als Map ueber Liste
                        List<int> numbers = new List<int>();
                        numbers.Add(1);
                        numbers.Add(2);
                        List<int> verdoppelt = MapAll(numbers, App.DoubleValue);
                        Console.WriteLine(verdoppelt[0]);
                        Console.WriteLine(verdoppelt[1]);

                        // is-Probe mit generischem Delegattyp
                        Console.WriteLine(drucke is Action<string>);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Hallo\nAusgabe: generisch\n42\nHallo\nAusgabe: Anna\nAusgabe: Ben\n2\n4\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestSystemDelegateBaseClass()
    {
        string source = """
            using System;

            namespace Demo
            {
                public delegate int Calculator(int a, int b);

                public class Tools
                {
                    public static int Add(int a, int b) { return a + b; }
                    public int Subtract(int a, int b) { return a - b; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Tools w = new Tools();

                        Calculator add = Tools.Add;
                        Calculator ziehe = w.Subtract;

                        // GetName: Name der Target-Method
                        Console.WriteLine(add.GetName());
                        Console.WriteLine(ziehe.GetName());

                        // GetTarget: null bei statisch, Empfänger bei Instanz
                        Console.WriteLine(add.GetTarget() == null);
                        Console.WriteLine(ziehe.GetTarget() != null);

                        // ToString
                        Console.WriteLine(add.ToString());

                        // is System.Delegate (baseClass aller Delegates)
                        Console.WriteLine(add is System.Delegate);

                        // Call weiterhin
                        Console.WriteLine(add(2, 3));
                        Console.WriteLine(ziehe(10, 4));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Add\nSubtract\ntrue\ntrue\ndelegate: Add\ntrue\n5\n6\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestReflection()
    {
        string source = """
            using System;
            using System.Reflection;

            namespace Demo
            {
                public struct Point
                {
                    public int X { get; }
                    public Point(int x) { this.X = x; }
                }

                public enum Color { Red, Green }

                public class App
                {
                    public int Counter;
                    private int secret;
                    public string Name { get; }
                    public int Width { get; set; }

                    public int DoubleValue(int x) { return x * 2; }
                    public static int Add(int a, int b) { return a + b; }
                }

                public class Program
                {
                    public static void Main(string[] args)
                    {
                        // Das laufende Package inspizieren.
                        Package ich = Package.Current();
                        Console.WriteLine(ich.GetName() == "Tests" || ich.GetName().Length > 0);

                        TypeInfo punkt = ich.FindType("Demo.Point");
                        Console.WriteLine(punkt.IsStruct);
                        Console.WriteLine(punkt.GetBaseTypeName());

                        Console.WriteLine(ich.FindType("Demo.Color").IsEnum);
                        Console.WriteLine(ich.FindType("Demo.App").IsClass);

                        // Member-Details von App
                        TypeInfo app = ich.FindType("Demo.App");
                        Console.WriteLine(app.GetFieldCount());        // Counter, geheim, Name-Backing, Width-Backing
                        Console.WriteLine(app.GetProperties().Length); // Name, Width

                        PropertyInfo width = app.GetProperty(1);
                        Console.WriteLine(width.GetName());
                        Console.WriteLine(width.HasGetter);
                        Console.WriteLine(width.HasSetter);

                        // Methods per Name search (Reihenfolge im Archiv ist nicht garantiert).
                        MethodInfo addiere = null;
                        MethodInfo[] alle = app.GetMethods();
                        for (int i = 0; i < alle.Length; i++)
                        {
                            if (alle[i].GetName() == "Add") { addiere = alle[i]; }
                        }
                        Console.WriteLine(addiere.IsStatic);
                        Console.WriteLine(addiere.GetParameterCount());
                        Console.WriteLine(addiere.GetParameterTypeName(0));
                        Console.WriteLine(addiere.GetReturnTypeName());

                        // Ein fremdes Package laden (die eigene .hxa-File newBuffer
                        // von der Festplatte) – nur zum Inspizieren.
                        Package fremd = Package.LoadPackage(args[0]);
                        Console.WriteLine(fremd.FindType("Demo.Point").IsStruct);
                        Console.WriteLine(fremd.FindType("Demo.NichtVorhanden") == null);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // Das Archiv als Datei ablegen, damit LoadPackage es laden kann.
        string path = Path.Combine(Path.GetTempPath(), "helix-refl-" + Guid.NewGuid().ToString("N") + ".hxa");
        File.WriteAllBytes(path, archive!);
        try
        {
            var (exit, outText, errText) = TestHost.Run(archive!, new[] { path });
            string expected = "true\ntrue\nSystem.ValueType\ntrue\ntrue\n4\n2\nWidth\ntrue\ntrue\ntrue\n2\nint\nint\ntrue\ntrue\n";
            return Check("Exit-Code 0", exit == 0, errText)
                && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
        }
        finally
        {
            File.Delete(path);
        }
    }


    private static bool TestExceptionStackTrace()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        try
                        {
                            A();
                        }
                        catch (Exception e)
                        {
                            // Der Trace gehört zum Exception-ObjectInfo:
                            Console.WriteLine(e.Message);
                            Console.WriteLine(e.StackTrace.Contains("::C"));
                            Console.WriteLine(e.StackTrace.Contains("::B"));
                            Console.WriteLine(e.StackTrace.Contains("::A"));
                            Console.WriteLine(e.StackTrace.Contains("::Main"));
                            Console.WriteLine(e.StackTrace.Contains("in src/Main.hx"));
                        }
                    }

                    public static void A() { B(); }
                    public static void B() { C(); }
                    public static void C() { throw new Exception("boom"); }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "boom\ntrue\ntrue\ntrue\ntrue\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestBitwiseOperators()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // Grundoperationen
                        Console.WriteLine(6 & 3);          // 2
                        Console.WriteLine(6 | 3);          // 7
                        Console.WriteLine(6 ^ 3);          // 5
                        Console.WriteLine(~6);             // -7
                        Console.WriteLine(1 << 4);         // 16
                        Console.WriteLine(16 >> 2);        // 4
                        Console.WriteLine(-16 >> 2);       // -4 (signenerhaltend)

                        // long
                        Console.WriteLine(1L << 40);       // 1099511627776
                        Console.WriteLine(~5L);            // -6
                        Console.WriteLine(-1024L >> 3);    // -128

                        // byte/char promoted zu int
                        byte b = 200;
                        Console.WriteLine(b & 255);        // 200
                        char c = 'A';
                        Console.WriteLine(c | 1);          // 65

                        // Präzedenz: & vor ^ vor |; + vor <<; == vor &
                        Console.WriteLine(1 | 2 ^ 3 & 4);  // 3
                        Console.WriteLine(1 << 2 + 3);     // 32
                        Console.WriteLine((6 & 2) == 2);   // true

                        // Flag-Muster
                        int flags = 5;
                        Console.WriteLine((flags & 4) != 0);  // true
                        flags = flags | 2;
                        Console.WriteLine((flags & 2) != 0);  // true
                        flags = flags & ~2;
                        Console.WriteLine((flags & 2) != 0);  // false
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "2\n7\n5\n-7\n16\n4\n-4\n1099511627776\n-6\n-128\n200\n65\n3\n32\ntrue\ntrue\ntrue\nfalse\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestStreamSystem()
    {
        string source = """
            using System;
            using System.IO;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // ---- MemoryStream: Roh-Bytes + Position ----
                        MemoryStream ms = new MemoryStream();
                        ms.WriteByte(65);
                        ms.WriteByte(66);
                        ms.WriteByte(67);
                        Console.WriteLine(ms.Length);          // 3
                        Console.WriteLine(ms.Position);        // 3
                        ms.Seek(0);
                        Console.WriteLine(ms.ReadByte());      // 65
                        Console.WriteLine(ms.ReadByte() == -1 == false);  // noch Daten
                        ms.Position = 2;
                        Console.WriteLine(ms.ReadByte());      // 67
                        Console.WriteLine(ms.ReadByte() == -1);  // Ende

                        // ---- Text: UTF-8 mit Umlauten ----
                        MemoryStream textSpeicher = new MemoryStream();
                        TextStreamWriter raus = new TextStreamWriter(textSpeicher);
                        raus.WriteLine("Erste Zeile");
                        raus.WriteLine("Umlaute: ÄÖÜ äöü ß");
                        raus.Write("Rest");
                        raus.Close();

                        textSpeicher.Position = 0;
                        TextStreamReader rein = new TextStreamReader(textSpeicher);
                        string z1 = rein.ReadLine();
                        string z2 = rein.ReadLine();
                        Console.WriteLine(z1);                 // Erste Line
                        Console.WriteLine(z2.Length);          // 18 (Zeichen, nicht Bytes)
                        Console.WriteLine(rein.ReadAll());     // Rest
                        Console.WriteLine(rein.ReadLine() == null);  // Ende

                        // ---- Binär: Little-Endian, signed, Strings ----
                        MemoryStream binSpeicher = new MemoryStream();
                        BinaryStreamWriter bin = new BinaryStreamWriter(binSpeicher);
                        bin.WriteInt(42);
                        bin.WriteInt(-123456);
                        bin.WriteLong(9000000000L);
                        bin.WriteLong(-9000000000L);
                        bin.WriteBool(true);
                        bin.WriteString("Grüße");
                        bin.Close();

                        binSpeicher.Position = 0;
                        BinaryStreamReader binIn = new BinaryStreamReader(binSpeicher);
                        Console.WriteLine(binIn.ReadInt());            // 42
                        Console.WriteLine(binIn.ReadInt());            // -123456
                        Console.WriteLine(binIn.ReadLong());           // 9000000000
                        Console.WriteLine(binIn.ReadLong());           // -9000000000
                        Console.WriteLine(binIn.ReadBool());           // true
                        Console.WriteLine(binIn.ReadString());         // Grüße

                        // ---- widthConversion: long-Arithmetik ----
                        long value = 0;
                        value = value + 9000000000L;
                        Console.WriteLine(value);               // 9000000000
                        value = value - 1;
                        Console.WriteLine(value);               // 8999999999
                        double d = 5;                           // int -> double
                        d = d / 2;
                        Console.WriteLine(d);                   // 2.5
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\n3\n65\ntrue\n67\ntrue\nErste Zeile\n18\nRest\ntrue\n42\n-123456\n9000000000\n-9000000000\ntrue\nGrüße\n9000000000\n8999999999\n2.5\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestSpanViews()
    {
        string source = """
            using System;

            namespace Demo
            {
                // Span<T> als classField (gemanagter Cursor; in .NET wäre
                // dafür Memory<T> nötig — der GC verfolgt hier überall).
                public class BufferHolder
                {
                    private Span<byte> view;
                    private int position;

                    public BufferHolder(byte[] data)
                    {
                        this.view = new Span<byte>(data);
                        this.position = 0;
                    }

                    public byte Take()
                    {
                        byte b = this.view[this.position];
                        this.position = this.position + 1;
                        return b;
                    }

                    public int Remaining { get { return this.view.Length - this.position; } }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Dereferenzieren + Write durch die Sicht
                        int[] numbers = new int[] { 10, 20, 30, 40, 50 };
                        Span<int> s = new Span<int>(numbers);
                        Span<int> p = s.Slice(2);
                        Console.WriteLine(p[0]);           // 30
                        p = p.Slice(2);                    // "p += 2"
                        Console.WriteLine(p[0]);           // 50
                        p[0] = 99;                         // writes ins Base-Array
                        Console.WriteLine(numbers[4]);      // 99

                        // rangeError sind garantiert
                        try { p[1] = 1; Console.WriteLine("kein Fehler"); }
                        catch (IndexOutOfRangeException) { Console.WriteLine("Index-Fehler"); }
                        try { s.Slice(3, 5); Console.WriteLine("kein Fehler"); }
                        catch (IndexOutOfRangeException) { Console.WriteLine("Slice-Fehler"); }

                        // Fill / IndexOf / CopyTo / ToArray
                        s.Slice(0, 3).Fill(7);
                        Console.WriteLine(numbers[0]);      // 7
                        Console.WriteLine(s.IndexOf(40));  // 3
                        Span<int> target = new Span<int>(new int[2]);
                        s.Slice(3, 2).CopyTo(target);
                        Console.WriteLine(target[0]);        // 40
                        Console.WriteLine(s.ToArray().Length);  // 5

                        // ReadOnlySpan: nur reading, für Text
                        ReadOnlySpan<int> reading = s.AsReadOnly();
                        Console.WriteLine(reading[3]);      // 40
                        ReadOnlySpan<char> text = new ReadOnlySpan<char>("Hä".ToCharArray());
                        Console.WriteLine(text.Length);    // 2
                        Console.WriteLine(text.Slice(1)[0]);  // ä

                        // Binär-Parsing: [2 Bytes Länge][Nutzdaten]
                        byte[] raw = new byte[] { 0, 2, 65, 66, 99 };
                        Span<byte> buffer = new Span<byte>(raw);
                        int length = (buffer[0] << 8) | buffer[1];
                        Span<byte> data = buffer.Slice(2, length);
                        Console.WriteLine(data[0]);       // 65
                        Console.WriteLine(data[1]);       // 66
                        Console.WriteLine(data.Length);   // 2

                        // Cursor über ein classField
                        BufferHolder halter = new BufferHolder(raw);
                        Console.WriteLine(halter.Take());  // 0
                        Console.WriteLine(halter.Remaining);    // 4
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "30\n50\n99\nIndex-Fehler\nSlice-Fehler\n7\n3\n40\n5\n40\n2\nä\n65\n66\n2\n0\n4\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestDocComments()
    {
        string source = """
            using System;
            using System.Reflection;

            /// Repraesentiert einen 2D-Punkt mit Wert-Semantik.
            /// Instanzen sind unveraenderlich.
            [Doc("Beispielklasse")]
            public struct Point
            {
                /// X-Koordinate.
                public int X { get; }

                /// Y-Koordinate.
                public int Y { get; }

                [Deprecated("Nutze den Konstruktor")]
                public static Point Origin() { return new Point(0, 0); }

                public Point(int x, int y)
                {
                    this.X = x;
                    this.Y = y;
                }
            }

            namespace Demo
            {
                public class Program
                {
                    /// Einstiegspunkt der Anwendung.
                    public static void Main()
                    {
                        Package ich = Package.Current();
                        TypeInfo punkt = ich.FindType("Point");

                        // Dokumentation ueber mehrere ///-Lines.
                        Console.WriteLine(punkt.GetDocumentation().Contains("2D-Punkt"));
                        Console.WriteLine(punkt.GetDocumentation().Contains("unveraenderlich"));

                        // Classes-Attribut
                        Console.WriteLine(punkt.GetAttributeCount());
                        AttributeInfo a = punkt.GetAttribute(0);
                        Console.WriteLine(a.GetName());
                        Console.WriteLine(a.GetValue());

                        // Methods-Attribut mit Argument
                        MethodInfo origin = null;
                        MethodInfo[] alle = punkt.GetMethods();
                        for (int i = 0; i < alle.Length; i++)
                        {
                            if (alle[i].GetName() == "Origin") { origin = alle[i]; }
                        }
                        Console.WriteLine(origin.GetAttributeCount());
                        Console.WriteLine(origin.GetAttribute(0).GetName());
                        Console.WriteLine(origin.GetAttribute(0).GetValue());

                        // Property-Doku
                        Console.WriteLine(punkt.GetProperty(0).GetDocumentation());
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\ntrue\n1\nDoc\nBeispielklasse\n1\nDeprecated\nNutze den Konstruktor\nX-Koordinate.\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestDocCommand()
    {
        // "helix doc" erzeugt pro Typ eine Markdown-Datei im Namespaces-
        // Ordner plus eine index.md mit verlinkter Typ-Tabelle.
        string source = """
            using System;

            /// Werkzeuge für Zahlen.
            public class MathHelper
            {
                /// Verdoppelt den Wert.
                public static int DoubleValue(int value) { return value * 2; }
            }

            namespace Demo
            {
                /// Ein 2D-Punkt.
                public struct Point
                {
                    /// X-Anteil.
                    public int X;
                }

                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("ok");
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        string kennung = Guid.NewGuid().ToString("N");
        string archivPfad = Path.Combine(Path.GetTempPath(), "helix-doc-" + kennung + ".hxa");
        string ordner = Path.Combine(Path.GetTempPath(), "helix-doc-" + kennung);
        File.WriteAllBytes(archivPfad, archive!);
        try
        {
            var cliArgs = CliArguments.Parse(new[] { "doc", archivPfad, "--out", ordner });
            int exit = Helix.Cli.DocCommand.Run(cliArgs);
            if (exit != 0) return Fail("helix doc fehlgeschlagen", "Exit-Code " + exit.ToString());

            string index = File.ReadAllText(Path.Combine(ordner, "index.md"));
            string mathe = File.ReadAllText(Path.Combine(ordner, "MathHelper.md"));
            string punkt = File.ReadAllText(Path.Combine(ordner, "Demo", "Point.md"));

            return Check("Index listet beide Typen verlinkt",
                    index.Contains("[MathHelper](MathHelper.md)") && index.Contains("[Point](Demo/Point.md)")
                    && index.Contains("Werkzeuge für Zahlen."), "war: '" + index + "'")
                && Check("Typ-Datei im Wurzel-Ordner",
                    mathe.Contains("# class MathHelper") && mathe.Contains("Verdoppelt den Wert.")
                    && mathe.Contains("[← Index](index.md)"), "war: '" + mathe + "'")
                && Check("Typ-Datei im Namespace-Ordner",
                    punkt.Contains("# struct Point") && punkt.Contains("Ein 2D-Punkt.")
                    && punkt.Contains("[← Index](../index.md)"), "war: '" + punkt + "'");
        }
        finally
        {
            Directory.Delete(ordner, recursive: true);
            File.Delete(archivPfad);
        }
    }

    private static bool TestBclHcsTests()
    {
        // Die BCL-Unit-Tests (bcl/Tests/*.hx) per helix test ausführen —
        // die BCL testet sich damit in ihrer eigenen Sprache.
        string testsDir = Path.Combine(TestHost.RepoRoot, "bcl", "Tests");
        var cliArgs = CliArguments.Parse(new[] { "test", testsDir, "--bcl", TestHost.WriteBclFile() });
        int exit = Helix.Cli.TestCommand.Run(cliArgs);
        return Check("BCL-Unit-Tests bestanden (Exit 0)", exit == 0, "Exit-Code " + exit.ToString());
    }

    private static bool TestUnitTestSystem()
    {
        // Test-Modus: test-Methoden werden entdeckt, der Compiler erzeugt
        // den Lauf; ein absichtlich fehlschlagender Test zaehlt als Fehlschlag.
        string source = """
            using System.UnitTest;

            namespace Demo
            {
                public class Calculator
                {
                    public static int Add(int a, int b) { return a + b; }
                    public static int Divide(int a, int b) { return a / b; }
                }

                public class CalculatorTests
                {
                    test public static void AddsCorrectly()
                    {
                        Assert.Equal(4, Calculator.Add(2, 2));
                        Assert.Equal(0, Calculator.Add(0, 0));
                    }

                    test public static void NegativeZahlen()
                    {
                        Assert.Equal(-3, Calculator.Add(-1, -2));
                    }

                    test public static void DivisionDurchNullWirft()
                    {
                        Assert.Throws(() => Calculator.Divide(1, 0));
                    }

                    test public static void IntentionallyFails()
                    {
                        Assert.Equal(5, Calculator.Add(2, 2));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        bool ausgabeOk = outText.Contains("✓ Demo.CalculatorTests::AddsCorrectly")
                         && outText.Contains("✗ Demo.CalculatorTests::IntentionallyFails")
                         && outText.Contains("3 bestanden, 1 fehlgeschlagen (4 gesamt)");
        return Check("Exit-Code 1 (1 Fehlschlag)", exit == 1, "war: " + exit)
            && Check("Ausgabe", ausgabeOk, "war: '" + outText + "'");
    }

    private static bool TestTestModifierUndMocks()
    {
        // test-Klasse (alle Methoden automatisch Tests) + test-Methoden +
        // Main läuft beim Testlauf NICHT + Interface- und Klassen-Mocks +
        // AssertCollection/Verify.
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public interface IStore
                {
                    string Read(string key);
                    void Write(string key, string value);
                }

                public class Animal
                {
                    public virtual string Sound() { return "Wuff"; }
                }

                test public class CalculatorTests
                {
                    public static void AddsCorrectly()
                    {
                        Assert.Equal(4, Calculator.Add(2, 2));
                    }

                    [Ignore("später")]
                    public static void NotYet()
                    {
                        Assert.Fail("läuft nicht");
                    }
                }

                public class Calculator
                {
                    public static int Add(int a, int b) { return a + b; }
                    public static int Divide(int a, int b) { return a / b; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine("Main lief!");
                    }

                    test public static void InterfaceMock()
                    {
                        Mock<IStore> store = new Mock<IStore>();
                        store.SetupRead((string k) => "Wert");

                        IStore replacement = store;
                        Assert.Equal("Wert", replacement.Read("k"));

                        replacement.Write("a", "b");
                        Verify.Called(store.Log(), "Read");
                        Verify.CallCount(store.Log(), "Write", 1);
                    }

                    test public static void ClassMock()
                    {
                        Mock<Animal> animal = new Mock<Animal>();
                        animal.SetupSound(() => "Miau!");
                        Animal dog = animal;
                        Assert.Equal("Miau!", dog.Sound());
                    }

                    test public static void Collections()
                    {
                        int[] expected = new int[] { 1, 2, 3 };
                        int[] actual = new int[] { 1, 2, 3 };
                        AssertCollection.Equal(expected, actual);

                        List<string> names = new List<string>();
                        names.Add("Anna");
                        AssertCollection.Contains(names, "Anna");
                        AssertCollection.Count(names, 1);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        bool ausgabeOk = outText.Contains("✓ Demo.CalculatorTests::AddsCorrectly")
                         && outText.Contains("⊘ Demo.CalculatorTests::NotYet — übersprungen: später")
                         && outText.Contains("✓ Demo.Program::InterfaceMock")
                         && outText.Contains("✓ Demo.Program::ClassMock")
                         && outText.Contains("✓ Demo.Program::Collections")
                         && outText.Contains("4 bestanden, 0 fehlgeschlagen, 1 übersprungen (4 gesamt).")
                         && !outText.Contains("Main lief!");
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe (Main lief nicht)", ausgabeOk, "war: '" + outText + "'");
    }

    private static bool TestTestStripping()
    {
        // Normal-Build: test-Member duerfen nicht im Archiv landen.
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public class Calculator
                {
                    public static int Add(int a, int b) { return a + b; }
                }

                test public class TestHelper
                {
                    public static int HelperWert() { return 42; }
                }

                public class Tests
                {
                    test public static void AddsCorrectly()
                    {
                        Assert.Equal(4, Calculator.Add(2, 2));
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine(Calculator.Add(1, 1));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);

        // Die Tests sind gestrippt — das Archiv enthaelt sie nicht.
        string alsText = System.Text.Encoding.UTF8.GetString(archive!);
        bool gestrippt = !alsText.Contains("AddsCorrectly") && !alsText.Contains("TestHelper");
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == "2\n", "war: '" + outText + "'")
            && Check("test-Code gestrippt", gestrippt, "Testcode im Archiv gefunden");
    }


    private static bool TestLambdas()
    {
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public class MathHelper
                {
                    public static int Dividiere(int a, int b) { return a / b; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Expression-Body, typinferierte Parameter
                        Func<int, int> verdoppeln = x => x * 2;
                        Console.WriteLine(verdoppeln(21));

                        // Zwei Parameter
                        Func<int, int, int> addiere = (a, b) => a + b;
                        Console.WriteLine(addiere(2, 3));

                        // Explizite parameterTypes
                        Func<int, int, int> subtrahiere = (int a, int b) => a - b;
                        Console.WriteLine(subtrahiere(10, 4));

                        // Blockkörper mit lokalen Variablen
                        Func<int, int> fakultaet = n =>
                        {
                            int result = 1;
                            for (int i = 2; i <= n; i++) { result = result * i; }
                            return result;
                        };
                        Console.WriteLine(fakultaet(5));

                        // Action als Variable, mehrfach callable
                        Action begruessung = () => Console.WriteLine("Hallo vom Lambda!");
                        begruessung();

                        // Inline in Assert.Throws (keine helperMethod nötig)
                        Assert.Throws(() => MathHelper.Dividiere(1, 0));
                        Console.WriteLine("Throws inline OK");

                        // Delegat-Alias
                        Func<int, int> alias = verdoppeln;
                        Console.WriteLine(alias(50));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "42\n5\n6\n120\nHallo vom Lambda!\nThrows inline OK\n100\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestCapturingLambdas()
    {
        // Erfassende Lambdas: Variablen leben in einer Display-Klasse
        // (__Closure_N); Mutationen sind sichtbar, mehrere Lambdas teilen
        // sich dieselbe Variable, this wird mit erfasst.
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    static int Main()
                    {
                        int error = 0;

                        // 1) Mutation im Lambda ist außen sichtbar
                        int counter = 0;
                        Action erhoehen = () => { counter = counter + 1; };
                        erhoehen();
                        erhoehen();
                        erhoehen();
                        if (counter != 3) { error++; }
                        Console.WriteLine("1: " + counter);

                        // 2) Mutation NACH Lambda-creation bleibt sichtbar
                        int a = 10;
                        int b = 20;
                        Func<int> summe = () => a + b;
                        a = 100;
                        if (summe() != 120) { error++; }
                        Console.WriteLine("2: " + summe());

                        // 3) Zwei Lambdas teilen sich dieselbe Variable
                        int gemeinsam = 0;
                        Action plus = () => { gemeinsam = gemeinsam + 5; };
                        Action minus = () => { gemeinsam = gemeinsam - 2; };
                        plus(); plus(); minus();
                        if (gemeinsam != 8) { error++; }
                        Console.WriteLine("3: " + gemeinsam);

                        // 4) Capture in einer Loop
                        int total = 0;
                        for (int i = 0; i < 5; i++)
                        {
                            int captured = i;
                            Action addToTotal = () => { total = total + captured; };
                            addToTotal();
                        }
                        if (total != 10) { error++; }
                        Console.WriteLine("4: " + total);

                        // 5) this-Capture: Lambda nutzt Instanzfeld
                        Counter calc = new Counter();
                        calc.Run();
                        if (calc.value != 7) { error++; }
                        Console.WriteLine("5: " + calc.value);

                        // 6) Erfasster Parameter
                        if (Doubler(21)() != 42) { error++; }
                        Console.WriteLine("6: " + Doubler(21)());

                        // 7) Verschachtelte Lambdas teilen die Display-ClassInfo
                        Func<int> nested = create(3);
                        if (nested() != 30) { error++; }
                        Console.WriteLine("7: " + nested());

                        Console.WriteLine(error == 0 ? "ALLE OK" : "FEHLER: " + error);
                        return error == 0 ? 0 : 1;
                    }

                    static Func<int> Doubler(int value)
                    {
                        return () => value * 2;
                    }

                    static Func<int> create(int baseType)
                    {
                        int factor = 10;
                        Func<int> outer = () =>
                        {
                            Func<int> inner = () => baseType * factor;
                            return inner();
                        };
                        return outer;
                    }
                }

                public class Counter
                {
                    public int value;

                    public void Run()
                    {
                        value = 5;
                        Action plus = () => { value = value + 2; };
                        plus();
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "1: 3\n2: 120\n3: 8\n4: 10\n5: 7\n6: 42\n7: 30\nALLE OK\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestExtensionClasses()
    {
        // Erweiterungsmethoden: Empfänger am Klassenkopf, Lowering zu
        // statischem Call. Instanz-Member gewinnen, private Methoden sind
        // statische Helfer, generische Empfänger unifizieren Typparameter.
        string source = """
            using System;
            using Demo.Text;

            namespace Demo
            {
                public class Program
                {
                    static int Main()
                    {
                        string name = "Helix";
                        Console.WriteLine(name.Mirror());
                        Console.WriteLine(name.Repeat(2));
                        Console.WriteLine(name.Separate("-", 2));

                        List<int> numbers = new List<int>();
                        numbers.Add(5); numbers.Add(1); numbers.Add(9);
                        Console.WriteLine(numbers.Largest());
                        return 0;
                    }
                }
            }

            namespace Demo.Text
            {
                public extension class TextExtensions(string text)
                {
                    /// Dreht den Text um.
                    public string Mirror()
                    {
                        string result = "";
                        for (int i = text.Length - 1; i >= 0; i--)
                        {
                            result = result + text[i];
                        }
                        return result;
                    }

                    /// Repeated den Text n-mal.
                    public string Repeat(int n)
                    {
                        string result = "";
                        for (int i = 0; i < n; i++) { result = result + text; }
                        return result;
                    }

                    /// Trennt den Text nach jeder n-ten Stelle.
                    public string Separate(string separator, int chunk)
                    {
                        string result = "";
                        for (int i = 0; i < text.Length; i++)
                        {
                            if (i > 0 && i % chunk == 0) { result = result + separator; }
                            result = result + text[i];
                        }
                        return result;
                    }

                    /// Privater Helfer — keine Erweiterung.
                    private static string DoubleValue(string s)
                    {
                        return s + s;
                    }
                }

                public extension class CollectionExtensions<T>(List<T> list)
                {
                    /// Größtes Element über die Textdarstellung (Demo).
                    public T Largest()
                    {
                        T largest = list[0];
                        for (int i = 1; i < list.Count; i++)
                        {
                            if (Compare(list[i], largest) > 0) { largest = list[i]; }
                        }
                        return largest;
                    }

                    /// Privater Helfer: compares die Textdarstellung.
                    private static int Compare(T a, T b)
                    {
                        string sa = a.ToString();
                        string sb = b.ToString();
                        if (sa.Length != sb.Length) { return sa.Length - sb.Length; }
                        for (int i = 0; i < sa.Length; i++)
                        {
                            if (sa[i] != sb[i]) { return sa[i] - sb[i]; }
                        }
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "xileH\nHelixHelix\nHe-li-x\n9\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestLinqExtensions()
    {
        // System.Linq: Erweiterungen auf IEnumerable<T> — First/FirstOrDefault/
        // Where/Select/Count/Any/All/Contains/ToList/ToArray/Last, auch
        // verkettet (Count() gegen die Count-Property, wie in C#).
        string source = """
            using System;
            using System.Linq;

            namespace Demo
            {
                public class Program
                {
                    static int Main()
                    {
                        List<int> numbers = new List<int>();
                        numbers.Add(5); numbers.Add(1); numbers.Add(9); numbers.Add(3); numbers.Add(7);

                        Console.WriteLine(numbers.First());
                        Console.WriteLine(numbers.First(x => x > 4));
                        Console.WriteLine(numbers.FirstOrDefault(x => x > 100) == 0);

                        List<int> large = numbers.Where(x => x > 2).ToList();
                        Console.WriteLine(large.Count);
                        Console.WriteLine(large.Any(x => x > 8));
                        Console.WriteLine(numbers.All(x => x > 0));
                        Console.WriteLine(numbers.Contains(9));
                        Console.WriteLine(numbers.Contains(99));

                        List<string> texte = numbers.Select<string>(x => "n" + x).ToList();
                        Console.WriteLine(texte.First());

                        int[] arr = numbers.ToArray();
                        Console.WriteLine(arr.Length);
                        Console.WriteLine(numbers.Last());

                        List<string> names = new List<string>();
                        names.Add("Anna"); names.Add("Ben"); names.Add("Clara");
                        Console.WriteLine(names.Where(n => n.Length > 3).Count());
                        Console.WriteLine(names.FirstOrDefault(n => n.StartsWith("B")));
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "5\n5\nfalse\n4\ntrue\ntrue\ntrue\nfalse\nn5\n5\n7\n2\nBen\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestLinqSortAndSets()
    {
        // OrderBy/ThenBy (stabil, mehrstufig über OrderedSequence<T>) sowie
        // Mengen-/Zusammenführ-Operationen: Concat, Union, Except, Zip,
        // Distinct, Reverse, Take, Skip.
        string source = """
            using System;
            using System.Linq;

            namespace Demo
            {
                public class Person
                {
                    public string Name;
                    public int Alter;

                    public Person(string name, int alter)
                    {
                        this.Name = name;
                        this.Alter = alter;
                    }
                }

                public class Program
                {
                    static int Main()
                    {
                        List<Person> people = new List<Person>();
                        people.Add(new Person("Ben", 31));
                        people.Add(new Person("Anna", 28));
                        people.Add(new Person("Clara", 28));
                        people.Add(new Person("Dieter", 35));

                        // Mehrstufig: Alter, dann Name (ThenBy ist stabil).
                        List<string> ordered = people
                            .OrderBy(p => p.Alter)
                            .ThenBy(p => p.Name)
                            .Select<string>(p => p.Name + "@" + p.Alter)
                            .ToList();
                        foreach (string name in ordered) { Console.WriteLine(name); }

                        List<int> numbers = new List<int>();
                        numbers.Add(3); numbers.Add(1); numbers.Add(2);
                        List<int> sorted = numbers.OrderBy(x => x).ToList();
                        Console.WriteLine(sorted[0] + "," + sorted[1] + "," + sorted[2]);

                        List<int> a = new List<int>();
                        a.Add(1); a.Add(2);
                        List<int> b = new List<int>();
                        b.Add(3);
                        Console.WriteLine(a.Concat(b).Count);

                        List<int> withDuplicates = new List<int>();
                        withDuplicates.Add(1); withDuplicates.Add(2); withDuplicates.Add(2);
                        Console.WriteLine(withDuplicates.Union(b).Count);
                        Console.WriteLine(withDuplicates.Distinct().Count);

                        List<int> exclusion = new List<int>();
                        exclusion.Add(2);
                        Console.WriteLine(withDuplicates.Except(exclusion).Count);

                        List<string> names = new List<string>();
                        names.Add("x"); names.Add("y");
                        List<string> combined = numbers.Zip<string, string>(names, (number, text) => number + text);
                        Console.WriteLine(combined[0] + combined[1]);

                        Console.WriteLine(numbers.Reverse().First());
                        Console.WriteLine(numbers.Take(2).Count());
                        Console.WriteLine(numbers.Skip(1).First());
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Anna@28\nClara@28\nBen@31\nDieter@35\n1,2,3\n3\n3\n2\n1\n3x1y\n2\n2\n1\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestExpressionTrees()
    {
        // Lambdas an Expression<T> bauen einen inspizierbaren BCL-Baum
        // (kein Bytecode): NodeType, Parameter, Member, erfasste Variablen
        // (Member über die Display-Constant, .NET-artig) und Formatter.
        string source = """
            using System;
            using System.Linq.Expressions;

            namespace Demo
            {
                public class Person
                {
                    public string Name;
                    public int Alter;

                    public Person(string name, int alter)
                    {
                        this.Name = name;
                        this.Alter = alter;
                    }
                }

                public class Program
                {
                    static int Main()
                    {
                        Expression<Func<int, bool>> f = x => x > 5 && x < 100;
                        LambdaExpression lam = f;
                        Console.WriteLine(lam.NodeType == ExpressionType.Lambda);
                        Console.WriteLine(lam.Parameters.Length);
                        Console.WriteLine(lam.Parameters[0].Name);

                        BinaryExpression body = (BinaryExpression)lam.Body;
                        Console.WriteLine(body.NodeType == ExpressionType.AndAlso);
                        Console.WriteLine(ExpressionFormatter.Format(f));

                        // Member + erfasste Variable (.NET-artig über die Display-Constant)
                        int grenzwert = 30;
                        Expression<Func<Person, bool>> filter = p => p.Alter > grenzwert;
                        BinaryExpression comparison = (BinaryExpression)((LambdaExpression)filter).Body;
                        MemberExpression member = (MemberExpression)comparison.Left;
                        Console.WriteLine(member.MemberName);
                        Console.WriteLine(member.Target.NodeType == ExpressionType.Parameter);
                        MemberExpression erfasst = (MemberExpression)comparison.Right;
                        Console.WriteLine(erfasst.Target.NodeType == ExpressionType.Constant);

                        // Ternär + Binary mit Call
                        Expression<Func<int, string>> description = n => n > 0 ? "positiv" : "sonst";
                        Console.WriteLine(ExpressionFormatter.Format(description));
                        Expression<Func<string, int>> length = s => s.Length * 2;
                        Console.WriteLine(ExpressionFormatter.Format(length));
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\n1\nx\ntrue\n(x) => ((x > 5) && (x < 100))\nAlter\ntrue\ntrue\n"
            + "(n) => ((n > 0) ? positiv : sonst)\n(s) => (s.Length * 2)\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestExpressionCompile()
    {
        // Compile(): Der Baum wird einmal in HCS-Bytecode übersetzt (das
        // Laufzeit-Äquivalent zum LambdaCompiler in .NET); der Delegat läuft
        // mit voller VM-Performance. Erfasste Variablen bleiben live sichtbar
        // (Member-Zugriff über die Display-Instanz).
        string source = """
            using System;
            using System.Linq.Expressions;

            namespace Demo
            {
                public class Program
                {
                    static int Main()
                    {
                        Expression<Func<int, bool>> check = x => x > 5 && x < 100;
                        Func<int, bool> istGueltig = check.Compile();
                        Console.WriteLine(istGueltig(10));
                        Console.WriteLine(istGueltig(3));
                        Console.WriteLine(istGueltig(150));

                        Expression<Func<int, int>> verdoppelt = n => n * 2 + 1;
                        Func<int, int> rechne = verdoppelt.Compile();
                        Console.WriteLine(rechne(20));

                        int grenzwert = 30;
                        Expression<Func<int, bool>> filter = n => n > grenzwert;
                        Func<int, bool> gefiltert = filter.Compile();
                        Console.WriteLine(gefiltert(50));
                        grenzwert = 100;
                        Console.WriteLine(gefiltert(50));
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\nfalse\nfalse\n41\ntrue\nfalse\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestVarAndNullable()
    {
        // var: Typ-Inferenz vom Initializer (alle Formen), in for/foreach.
        // ?: Nullable-Annotationen für Referenz-Typen (string, Klassen,
        // generische Typen, Arrays) — Wertetypen werden abgelehnt.
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Person
                {
                    public string Name;

                    public Person(string name)
                    {
                        this.Name = name;
                    }
                }

                public class Program
                {
                    static int Main()
                    {
                        var number = 42;
                        var text = "Helix";
                        var kommazahl = 1.5;
                        var list = new List<int>();
                        list.Add(7);
                        var person = new Person("Anna");
                        var numbers = new int[] { 1, 2, 3 };

                        Console.WriteLine(number + 1);
                        Console.WriteLine(text.Length);
                        Console.WriteLine(list.Count);
                        Console.WriteLine(person.Name);
                        Console.WriteLine(numbers[2]);

                        int summe = 0;
                        for (var i = 0; i < 5; i = i + 1) { summe = summe + i; }
                        Console.WriteLine(summe);

                        int produkt = 1;
                        foreach (var z in numbers) { produkt = produkt * z; }
                        Console.WriteLine(produkt);

                        string? vielleicht = null;
                        Console.WriteLine(vielleicht == null);
                        vielleicht = "gesetzt";
                        Console.WriteLine(vielleicht.Length);

                        Person? gefunden = new Person("Ben");
                        Console.WriteLine(gefunden.Name);

                        int[]? feld = null;
                        Console.WriteLine(feld == null);
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "43\n5\n1\nAnna\n3\n10\n6\ntrue\n7\nBen\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestOutRefParameters()
    {
        // out/ref-Parameter: Desugaring über OutRef<T>-Boxen (die VM bleibt
        // unberührt). Inline-Deklaration ("out int x"), bestehende Variable
        // ("out x"), ref mit Initialisierung, mehrere out-Parameter.
        string source = """
            using System;

            namespace Demo
            {
                public class Calculator
                {
                    public static int DivideWithRemainder(int dividend, int divisor, out int rest)
                    {
                        int quotient = dividend / divisor;
                        rest = dividend - quotient * divisor;
                        return quotient;
                    }

                    public static void Double(ref int value)
                    {
                        value = value * 2;
                    }
                }

                public class Program
                {
                    static int Main()
                    {
                        int quotient = Calculator.DivideWithRemainder(17, 5, out int rest);
                        Console.WriteLine(quotient);
                        Console.WriteLine(rest);

                        int r = 0;
                        Calculator.DivideWithRemainder(20, 6, out r);
                        Console.WriteLine(r);

                        int value = 21;
                        Calculator.Double(ref value);
                        Console.WriteLine(value);

                        int quotient2;
                        int rest2;
                        quotient2 = Calculator.DivideWithRemainder(100, 7, out rest2);
                        Console.WriteLine(quotient2);
                        Console.WriteLine(rest2);
                        return 0;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\n2\n2\n42\n14\n2\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestClosuresInTests()
    {
        // Closures funktionieren auch im Test-System (per-Test VM, test-
        // Modifikator) — hier mit Assert über einer erfassten Variablen.
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public class ClosureTests
                {
                    test public static void CounterCapture()
                    {
                        int counter = 0;
                        Action erhoehen = () => { counter = counter + 1; };
                        erhoehen();
                        erhoehen();
                        Assert.Equal(2, counter);
                    }

                    test public static void ParameterCapture()
                    {
                        Func<int> verdopple = BaseDoubler(21);
                        Assert.Equal(42, verdopple());
                    }

                    static Func<int> BaseDoubler(int baseType)
                    {
                        return () => baseType * 2;
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        return Check("Exit-Code 0", exit == 0, "war: " + exit)
            && Check("Beide Tests bestanden", outText.Contains("2 bestanden, 0 fehlgeschlagen (2 gesamt)"),
                "war: '" + outText + "'");
    }

    private static bool TestIgnoreAttribute()
    {
        string source = """
            using System.UnitTest;

            namespace Demo
            {
                public class Tests
                {
                    test public static void Funktioniert()
                    {
                        Assert.True(1 + 1 == 2);
                    }

                    [Ignore("noch nicht fertig")]
                    test public static void InArbeit()
                    {
                        Assert.Fail("sollte nicht laufen");
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        bool ausgabeOk = outText.Contains("⊘ Demo.Tests::InArbeit — übersprungen: noch nicht fertig")
                         && outText.Contains("1 bestanden, 0 fehlgeschlagen, 1 übersprungen (1 gesamt)");
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", ausgabeOk, "war: '" + outText + "'");
    }

    private static bool TestFileStreamAndUsing()
    {
        string source = """
            using System;
            using System.IO;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // Binär write + read (FileStream + Binary-Streams)
                        using (FileStream output = File.OpenWrite("daten.bin"))
                        {
                            BinaryStreamWriter writer = new BinaryStreamWriter(output);
                            writer.WriteInt(42);
                            writer.WriteLong(9000000000L);
                            writer.WriteString("Grüße");
                            writer.Close();
                        }

                        using (FileStream input = File.OpenRead("daten.bin"))
                        {
                            BinaryStreamReader reader = new BinaryStreamReader(input);
                            Console.WriteLine(reader.ReadInt());
                            Console.WriteLine(reader.ReadLong());
                            Console.WriteLine(reader.ReadString());
                        }

                        // using schließt auch bei Exceptions
                        bool closed = false;
                        try
                        {
                            using (FileStream file = File.OpenWrite("x.txt"))
                            {
                                closed = true;
                                throw new Exception("mittendrin");
                            }
                        }
                        catch (Exception)
                        {
                            Console.WriteLine("Gefangen");
                        }
                        Console.WriteLine(closed);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "42\n9000000000\nGrüße\nGefangen\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestTimeSpanUndPath()
    {
        string source = """
            using System;
            using System.IO;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // TimeSpan: Fabriken, Bestandteile, ToString
                        TimeSpan dauer = TimeSpan.FromSeconds(90.5);
                        Console.WriteLine(dauer.Minutes);
                        Console.WriteLine(dauer.Seconds);
                        Console.WriteLine(dauer.ToString());

                        // Arithmetik mit Operatoren
                        TimeSpan verdoppelt = dauer + dauer;
                        Console.WriteLine(verdoppelt.TotalSeconds);
                        Console.WriteLine(verdoppelt > dauer);
                        Console.WriteLine(dauer == TimeSpan.FromSeconds(90.5));

                        // Tage
                        TimeSpan tage = TimeSpan.FromDays(2.5);
                        Console.WriteLine(tage.Days);
                        Console.WriteLine(tage.ToString());

                        // DateTime + TimeSpan
                        DateTime frueher = DateTime.Now();
                        DateTime spaeter = frueher.Plus(TimeSpan.FromHours(3));
                        Console.WriteLine(frueher.until(spaeter).TotalHours > 2.9);
                        Console.WriteLine(spaeter > frueher);

                        // Path
                        string path = Path.Combine("ordner", "unter", "datei.txt");
                        Console.WriteLine(Path.GetFileName(path));
                        Console.WriteLine(Path.GetExtension(path));
                        Console.WriteLine(Path.GetDirectoryName(path));

                        // Path + File combined
                        string logPfad = Path.Combine("logs", "app.log");
                        Directory.CreateDirectory("logs");
                        File.WriteAllText(logPfad, "Eintrag");
                        Console.WriteLine(File.Exists(logPfad));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "1\n30\n00:01:30\n181\ntrue\ntrue\n2\n2.12:00:00\ntrue\ntrue\ndatei.txt\n.txt\nordner/unter\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestTestTimeout()
    {
        // [Timeout(ms)]: der CLI-Fluss — Liste abrufen, hängenden Test in
        // einer eigenen VM mit .NET-Wait abbrechen.
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                test public class Tests
                {
                    public static void Schnell()
                    {
                        Assert.True(1 + 1 == 2);
                    }

                    [Timeout(200)]
                    public static void HängtEwig()
                    {
                        while (true) { }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // 1) Liste abrufen (Modus "liste").
        var (listExit, listOut, _) = TestHost.Run(archive!, new[] { "liste" });
        if (listExit != 0) return Fail("Liste-Modus fehlgeschlagen", "");
        if (!listOut.Contains("TEST 0 Demo.Tests::Schnell 0")) return Fail("Liste: Schnell fehlt", listOut);
        if (!listOut.Contains("TEST 1 Demo.Tests::HängtEwig 200")) return Fail("Liste: Timeout-Wert fehlt", listOut);

        // 2) Den hängenden Test ausführen — bricht nach 200 ms ab.
        var task = System.Threading.Tasks.Task.Run(() =>
        {
            try { return TestHost.Run(archive!, new[] { "1" }).ExitCode; }
            catch { return -1; }
        });
        bool done = task.Wait(TimeSpan.FromSeconds(5));
        if (done) return Fail("Der hängende Test hat NICHT den Timeout ausgelöst", "Task beendete sich");

        return Check("Timeout bricht hängenden Test ab", !done, "");
    }

    private static bool TestPrimitiveAliases()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        Int32 x = 5;
                        Console.WriteLine(x + 1);
                        Double d = 1.5;
                        Console.WriteLine(d * 2);
                        Int64 l = 7;
                        Console.WriteLine(l + 1);
                        Console.WriteLine(l.ToString());
                        Char c = 'a';
                        Console.WriteLine(c < 'b');
                        Byte b = 3;
                        Console.WriteLine(b + 1);
                        Boolean bo = true;
                        Console.WriteLine(!bo);
                        String s = "hi";
                        Console.WriteLine(s + "!");
                        Console.WriteLine(Int32.Parse("42"));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "6\n3\n8\n7\ntrue\n4\nfalse\nhi!\n42\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestJsonReaderWriter()
    {
        string source = """
            using System;
            using System.Json;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        string source = "{ \"Name\": \"Anna\", \"Alter\": 42, \"Aktiv\": true, \"Notiz\": null, \"Tags\": [\"a\", \"b\"] }";
                        JsonValue value = JsonReader.Parse(source);
                        if (value is JsonObject obj)
                        {
                            Console.WriteLine(obj.ContainsKey("Name"));
                            if (obj["Name"] is JsonString name) { Console.WriteLine(name.Value); }
                            if (obj["Alter"] is JsonNumber alter) { Console.WriteLine(alter.Value == 42); }
                            if (obj["Aktiv"] is JsonBool aktiv) { Console.WriteLine(aktiv.Value); }
                            if (obj["Notiz"] is JsonNull) { Console.WriteLine("null"); }
                            if (obj["Tags"] is JsonArray tags)
                            {
                                Console.WriteLine(tags.Count);
                                foreach (JsonValue tag in tags)
                                {
                                    if (tag is JsonString t) { Console.WriteLine(t.Value); }
                                }
                            }
                        }

                        // Escapes und Zahlenformate
                        JsonValue escapes = JsonReader.Parse("\"Zeile\\nSchluss\\u00e4\"");
                        if (escapes is JsonString text) { Console.WriteLine(text.Value); }
                        Console.WriteLine(JsonWriter.Write(JsonReader.Parse("3.0")));
                        Console.WriteLine(JsonWriter.Write(JsonReader.Parse("0.5")));

                        // Round-Trip bleibt stabil
                        string kompakt = JsonWriter.Write(JsonReader.Parse(source));
                        Console.WriteLine(JsonWriter.Write(JsonReader.Parse(kompakt)) == kompakt);

                        // TryParse erkennt ungültiges JSON
                        JsonValue error;
                        Console.WriteLine(JsonReader.TryParse("{ kaputt", out error));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\nAnna\ntrue\ntrue\nnull\n2\na\nb\nZeile\nSchlussä\n3\n0.5\ntrue\nfalse\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestTcpClient()
    {
        string source = """
            using System;
            using System.IO;
            using System.Net;

            namespace Demo
            {
                public class Program
                {
                    public static void Main(string[] args)
                    {
                        using (TcpClient client = new TcpClient("127.0.0.1", Int32.Parse(args[0])))
                        {
                            NetworkStream stream = client.GetStream();
                            TextStreamWriter writer = new TextStreamWriter(stream);
                            writer.WriteLine("Hallo vom Helix-TcpClient");
                            TextStreamReader reader = new TextStreamReader(stream);
                            Console.WriteLine(reader.ReadLine());
                        }
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // C#-Gegenspieler: nimmt eine Zeile an und spiegelt sie.
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        string receive = "";
        var server = System.Threading.Tasks.Task.Run(() =>
        {
            using var client = listener.AcceptTcpClient();
            using var reader = new System.IO.StreamReader(client.GetStream());
            using var writer = new System.IO.StreamWriter(client.GetStream()) { AutoFlush = true };
            receive = reader.ReadLine() ?? "";
            writer.WriteLine("Echo: " + receive);
        });

        var (exit, outText, errText) = TestHost.Run(archive!, new[] { port.ToString() });
        if (!server.Wait(5000)) return Fail("Der C#-Server hat nicht rechtzeitig geantwortet", "");
        listener.Stop();
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Server-Empfang", receive == "Hallo vom Helix-TcpClient", "war: '" + receive + "'")
            && Check("Echo-Ausgabe", outText == "Echo: Hallo vom Helix-TcpClient\n", "war: '" + outText + "'");
    }

    private static bool TestTcpListener()
    {
        string source = """
            using System;
            using System.IO;
            using System.Net;

            namespace Demo
            {
                public class Program
                {
                    public static void Main(string[] args)
                    {
                        TcpListener server = new TcpListener(Int32.Parse(args[0]));
                        TcpClient client = server.AcceptTcpClient();
                        NetworkStream stream = client.GetStream();
                        TextStreamWriter writer = new TextStreamWriter(stream);
                        TextStreamReader reader = new TextStreamReader(stream);
                        string? line = reader.ReadLine();
                        Console.WriteLine("Empfangen: " + (line ?? "null"));
                        writer.WriteLine("Echo: " + (line ?? "null"));
                        client.Close();
                        server.Stop();
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // Freien Port finden ( kurz binden, wieder lösen ).
        int port;
        {
            var finder = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            finder.Start();
            port = ((System.Net.IPEndPoint)finder.LocalEndpoint).Port;
            finder.Stop();
        }

        // Der HCS-Server blockiert im Accept — parallel laufen lassen, der
        // C#-Client verbindet mit Wiederholung, bis der Listener bereit ist.
        var run = System.Threading.Tasks.Task.Run(() => TestHost.Run(archive!, new[] { port.ToString() }));
        string echo = "";
        bool verbunden = false;
        for (int versuch = 0; versuch < 50 && !verbunden; versuch++)
        {
            try
            {
                using var client = new System.Net.Sockets.TcpClient();
                client.Connect("127.0.0.1", port);
                using var stream = client.GetStream();
                using var writer = new System.IO.StreamWriter(stream) { AutoFlush = true };
                using var reader = new System.IO.StreamReader(stream);
                writer.WriteLine("Hallo vom C#-Client");
                echo = reader.ReadLine() ?? "";
                verbunden = true;
            }
            catch (System.Net.Sockets.SocketException)
            {
                System.Threading.Thread.Sleep(100);
            }
        }
        if (!run.Wait(10000)) return Fail("Der HCS-Server hat nicht rechtzeitig geantwortet", "");
        var (exit, outText, errText) = run.Result;
        return Check("Verbindung zustande", verbunden, "")
            && Check("Exit-Code 0", exit == 0, errText)
            && Check("Server-Empfang", outText == "Empfangen: Hallo vom C#-Client\n", "war: '" + outText + "'")
            && Check("Echo", echo == "Echo: Hallo vom C#-Client", "war: '" + echo + "'");
    }

    private static bool TestHttpClient()
    {
        string source = """
            using System;
            using System.Net.Http;

            namespace Demo
            {
                public class Program
                {
                    public static void Main(string[] args)
                    {
                        string baseType = "http://127.0.0.1:" + args[0];
                        HttpResponse response = HttpClient.Get(baseType + "/text");
                        Console.WriteLine(response.StatusCode.ToString());
                        Console.WriteLine(response.Body);

                        HttpResponse stueck = HttpClient.Get(baseType + "/chunked");
                        Console.WriteLine(stueck.Body);

                        HttpResponse echo = HttpClient.Post(baseType + "/echo", "text/plain", "Hallo zurueck");
                        Console.WriteLine(echo.StatusCode.ToString());
                        Console.WriteLine(echo.Body);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // C#-HTTP-Server: rohe Sockets (kein Puffer-Leser — der POST-Körper
        // muss nach den Kopfzeilen direkt aus dem Stream lesbar bleiben).
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        string postBody = "";
        var server = System.Threading.Tasks.Task.Run(() =>
        {
            for (int i = 0; i < 3; i++)
            {
                using var client = listener.AcceptTcpClient();
                var stream = client.GetStream();
                string anfrage = ReadUntilBlankLine(stream);
                string[] lines = anfrage.Split("\r\n");
                string startLine = lines[0];
                int length = 0;
                foreach (var z in lines)
                {
                    if (z.StartsWith("Content-Length:")) length = int.Parse(z.Substring(15).Trim());
                }

                if (startLine.StartsWith("GET /text"))
                {
                    WriteResponse(stream, "200 OK", System.Text.Encoding.UTF8.GetBytes("Hallo vom HTTP-Server"));
                }
                else if (startLine.StartsWith("GET /chunked"))
                {
                    byte[] first = System.Text.Encoding.UTF8.GetBytes("Stueck ");
                    byte[] zweites = System.Text.Encoding.UTF8.GetBytes("eins und zwei");
                    WriteHeader(stream, "HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nTransfer-Encoding: chunked\r\nConnection: close\r\n\r\n");
                    WriteHeader(stream, first.Length.ToString("x") + "\r\n");
                    stream.Write(first, 0, first.Length);
                    WriteHeader(stream, "\r\n" + zweites.Length.ToString("x") + "\r\n");
                    stream.Write(zweites, 0, zweites.Length);
                    WriteHeader(stream, "\r\n0\r\n\r\n");
                }
                else if (startLine.StartsWith("POST /echo"))
                {
                    var buffer = new byte[length];
                    int read = 0;
                    while (read < length)
                    {
                        int n = stream.Read(buffer, read, length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    postBody = System.Text.Encoding.UTF8.GetString(buffer, 0, read);
                    WriteResponse(stream, "200 OK", System.Text.Encoding.UTF8.GetBytes("Empfangen: " + postBody));
                }
            }
        });

        var (exit, outText, errText) = TestHost.Run(archive!, new[] { port.ToString() });
        if (!server.Wait(5000)) return Fail("Der C#-HTTP-Server hat nicht rechtzeitig geantwortet", "Ausgabe: '" + outText + "' Fehler: '" + errText + "'");
        listener.Stop();
        string expected = "200\nHallo vom HTTP-Server\nStueck eins und zwei\n200\nEmpfangen: Hallo zurueck\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("POST-Körper beim Server", postBody == "Hallo zurueck", "war: '" + postBody + "'")
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    /// <summary>Liest roh (byte-weise) bis zur Leerzeile — kein BufferedReader,
    /// damit nach den Kopfzeilen noch Körper-Bytes im Stream liegen.</summary>
    private static string ReadUntilBlankLine(System.IO.Stream stream)
    {
        var sb = new System.Text.StringBuilder();
        var buffer = new byte[1];
        while (true)
        {
            int n = stream.Read(buffer, 0, 1);
            if (n <= 0) break;
            sb.Append((char)buffer[0]);
            if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") break;
        }
        return sb.ToString();
    }

    private static void WriteHeader(System.IO.Stream stream, string text)
    {
        byte[] bytes = System.Text.Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void WriteResponse(System.IO.Stream stream, string status, byte[] body)
    {
        string kopf = "HTTP/1.1 " + status + "\r\nContent-Type: text/plain\r\nContent-Length: "
            + body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n";
        WriteHeader(stream, kopf);
        stream.Write(body, 0, body.Length);
    }


    private static bool TestStackQueueHashSort()
    {
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // Stack: LIFO
                        Stack<int> stapel = new Stack<int>();
                        stapel.Push(1); stapel.Push(2); stapel.Push(3);
                        Console.WriteLine(stapel.Pop());
                        Console.WriteLine(stapel.Peek());
                        Console.WriteLine(stapel.Count);
                        foreach (int wert in stapel) { Console.WriteLine("stapel: " + wert.ToString()); }

                        // Queue: FIFO (Ringpuffer über die Grenze hinweg)
                        Queue<string> warteschlange = new Queue<string>();
                        warteschlange.Enqueue("a"); warteschlange.Enqueue("b"); warteschlange.Enqueue("c");
                        warteschlange.Dequeue();
                        warteschlange.Enqueue("d");
                        Console.WriteLine(warteschlange.Peek());
                        Console.WriteLine(warteschlange.Count);
                        foreach (string wert in warteschlange) { Console.WriteLine("queue: " + wert); }

                        // HashSet: doppelte verworfen
                        HashSet<string> menge = new HashSet<string>();
                        Console.WriteLine(menge.Add("x"));
                        Console.WriteLine(menge.Add("x"));
                        menge.Add("y");
                        Console.WriteLine(menge.Count);
                        Console.WriteLine(menge.Contains("y"));
                        Console.WriteLine(menge.Remove("y"));
                        Console.WriteLine(menge.Remove("y"));

                        // List.Sort / SortBy (stabil)
                        List<string> namen = new List<string>();
                        namen.Add("Dieter"); namen.Add("Anna"); namen.Add("Clara");
                        namen.Sort((a, b) => a.CompareTo(b));
                        Console.WriteLine(namen[0] + "," + namen[2]);
                        List<int> zahlen = new List<int>();
                        zahlen.Add(30); zahlen.Add(10); zahlen.Add(20);
                        zahlen.SortBy(x => x);
                        Console.WriteLine(zahlen[0].ToString() + "," + zahlen[2].ToString());
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "3\n2\n2\nstapel: 2\nstapel: 1\nb\n3\nqueue: b\nqueue: c\nqueue: d\ntrue\nfalse\n2\ntrue\ntrue\nfalse\nAnna,Dieter\n10,30\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestRestpostenExtras()
    {
        string source = """
            using System;
            using System.Diagnostics;

            namespace Demo
            {
                public struct Point
                {
                    public int X;
                    public int Y;

                    public Point(int x, int y)
                    {
                        this.X = x;
                        this.Y = y;
                    }
                }

                public struct MitName
                {
                    public string Name { get; set; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Struct-Gleichheit automatisch (records-Stil)
                        Point a = new Point(2, 3);
                        Point b = new Point(2, 3);
                        Point c = new Point(2, 4);
                        Console.WriteLine(a == b);
                        Console.WriteLine(a != c);
                        Console.WriteLine(a == c);

                        // Struct mit Property (Backing-Feld zählt mit)
                        MitName n1 = new MitName();
                        MitName n2 = new MitName();
                        n1.Name = "Anna";
                        n2.Name = "Anna";
                        Console.WriteLine(n1 == n2);

                        // String: PadLeft/PadRight/Reverse
                        Console.WriteLine("7".PadLeft(3, '0'));
                        Console.WriteLine("abc".PadLeft(6));
                        Console.WriteLine("abc".PadRight(5, '.'));
                        Console.WriteLine("abc".Reverse());

                        // Stopwatch misst echte Zeit (mit Sleep-artigem Schleifenverbrauch)
                        Stopwatch uhr = Stopwatch.StartNew();
                        long summe = 0;
                        for (int i = 0; i < 200000; i++) { summe = summe + i; }
                        uhr.Stop();
                        Console.WriteLine(uhr.ElapsedMilliseconds > 0);
                        Console.WriteLine(summe > 0);

                        // Environment: PATH existiert praktisch immer
                        string pfad = Environment.GetEnvironmentVariable("PATH");
                        Console.WriteLine(pfad != null && pfad.Length > 0);
                        Console.WriteLine(Environment.GetEnvironmentVariable("HELIX_SICHER_NICHT_GESETZT_XYZ") == null);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "true\ntrue\nfalse\ntrue\n007\n   abc\nabc..\ncba\ntrue\ntrue\ntrue\ntrue\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }


    private static bool TestProcessStart()
    {
        string source = """
            using System;
            using System.Diagnostics;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // Ausgabe eines externen Programms lesen.
                        Process prozess = Process.Start("/bin/sh", "-c \"echo HalloVonExtern\"");
                        int exit = prozess.WaitForExit();
                        Console.WriteLine(exit);
                        Console.WriteLine(prozess.ReadOutput().Trim());

                        // Exit-Code durchreichen.
                        Process fehlerhaft = Process.Start("/bin/sh", "-c \"exit 42\"");
                        Console.WriteLine(fehlerhaft.WaitForExit());
                    }
                }
            }
            """;
        // /bin/sh gibt es nur auf POSIX-Systemen — andernfalls überspringen.
        if (!File.Exists("/bin/sh")) { return true; }
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "0\nHalloVonExtern\n42\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestRunnerFilter()
    {
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public class Calculator
                {
                    public static int Add(int a, int b) { return a + b; }
                }

                public class Tests
                {
                    test public static void AddsCorrectly()
                    {
                        Assert.Equal(4, Calculator.Add(2, 2));
                    }

                    test public static void SubtractsCorrectly()
                    {
                        Assert.Equal(5, Calculator.Add(3, 2));
                    }

                    test public static void CompletelyDifferent()
                    {
                        Assert.True(true);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // Ohne Filter: alle drei.
        var (_, alles, _) = TestHost.Run(archive!);
        bool alleDrei = alles.Contains("AddsCorrectly") && alles.Contains("SubtractsCorrectly") && alles.Contains("CompletelyDifferent");
        if (!alleDrei) return Fail("Ohne Filter laufen nicht alle Tests", alles);

        // Mit Filter: nur der passende.
        var (exit, outText, errText) = TestHost.Run(archive!, new[] { "--filter", "Subtracts" });
        bool nurEiner = outText.Contains("SubtractsCorrectly")
            && !outText.Contains("AddsCorrectly")
            && !outText.Contains("CompletelyDifferent");
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Filter trifft nur SubtractsCorrectly", nurEiner, "war: '" + outText + "'");
    }

    private static bool TestBytecodeVerification()
    {
        // Positiv: ein frisch kompiliertes Archiv besteht die Verifikation.
        string source = """
            using System;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        List<int> numbers = new List<int>();
                        numbers.Add(1);
                        Console.WriteLine(numbers[0]);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        using var reader = new ArchiveReader(archive!, "test-app");
        var fehler = reader.VerifyAll();
        if (fehler.Count > 0) return Fail("Korrektes Archiv wurde als ungültig markiert", string.Join("\n", fehler));

        // Negativ: eine Methode mit einem unbekannten Opcode (Byte 200)
        // und einer Slot-Referenz außerhalb der Locals — per Hand gebaut.
        var def = new TypeDefinition { FullName = "Demo.Böse" };
        var methode = new MethodDefinition
        {
            Name = "Kaputt",
            ReturnTypeRef = "void",
            LocalCount = 1,
            MaxStack = 8,
            Code = new byte[] { (byte)HelixOpCode.GeneratorFrame, 200, 5, 0, 0, (byte)HelixOpCode.Ret },
        };
        def.Methods.Add(methode);
        var verifikationsFehler = BytecodeVerifier.Verify(def);
        bool unbekannterOpcodeGefunden = verifikationsFehler.Any(f => f.Contains("Unbekannter Opcode 200"));
        if (!unbekannterOpcodeGefunden) return Fail("Der unbekannte Opcode wurde nicht erkannt", string.Join("\n", verifikationsFehler));

        // Slot außerhalb der Locals.
        methode.Code = new byte[] { (byte)HelixOpCode.GeneratorFrame, (byte)HelixOpCode.LdLoc, 99, 0, (byte)HelixOpCode.Ret };
        verifikationsFehler = BytecodeVerifier.Verify(def);
        bool slotGefunden = verifikationsFehler.Any(f => f.Contains("Slot 99"));
        if (!slotGefunden) return Fail("Der Slot-Überlauf wurde nicht erkannt", string.Join("\n", verifikationsFehler));

        // helix add: installiert eine Bibliothek versioniert in libs/.
        string libSource = """
            namespace MyLib
            {
                public class Tool
                {
                    public static int DoubleValue(int value) { return value * 2; }
                }
            }
            """;
        var (libSuccess, libDiag, libArchive) = TestHost.Compile(libSource, asLibrary: true);
        if (!libSuccess) return Fail("Bibliothek-Kompilierung fehlgeschlagen", libDiag);
        string libPfad = Path.Combine(Path.GetTempPath(), "helix-add-test-" + Guid.NewGuid().ToString("N") + ".lib.hxa");
        File.WriteAllBytes(libPfad, libArchive!);

        var cliArgs = CliArguments.Parse(new[] { "add", libPfad, "--project", Path.Combine(Path.GetTempPath(), "helix-add-projekt-" + Guid.NewGuid().ToString("N")) });
        int addExit = Helix.Cli.AddCommand.Run(cliArgs);
        if (addExit != 0) return Fail("helix add fehlgeschlagen", "Exit-Code " + addExit.ToString());
        bool installiert = Directory.GetFiles(Path.Combine(cliArgs.Option("project")!, "libs")).Length == 1;
        return Check("Bibliothek installiert", installiert, "")
            && Check("Korrektes Archiv verifiziert", fehler.Count == 0, "")
            && Check("Unbekannter Opcode erkannt", unbekannterOpcodeGefunden, "")
            && Check("Slot-Überlauf erkannt", slotGefunden, "");
    }


    private static bool TestRepeatSkipOnOs()
    {
        string source = """
            using System;
            using System.UnitTest;

            namespace Demo
            {
                public class Counter
                {
                    public static int Invocations;
                }

                public class Tests
                {
                    [Repeat(3)]
                    test public static void RunsThreeTimes()
                    {
                        Counter.Invocations = Counter.Invocations + 1;
                    }

                    test public static void CounterIsThree()
                    {
                        Assert.Equal(3, Counter.Invocations);
                    }

                    [SkipOnOs("windows")]
                    test public static void RunsHere()
                    {
                        Assert.True(true);
                    }

                    [SkipOnOs("linux")]
                    test public static void SkippedHere()
                    {
                        Assert.True(true);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source, testMode: true);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);

        // [Repeat(3)] läuft dreimal (danach steht der Zähler auf 3 — die
        // Suite führt alle Tests in EINER VM aus), [SkipOnOs("windows")]
        // läuft hier (linux), [SkipOnOs("linux")] wird zur Laufzeit
        // übersprungen und in der Zusammenfassung gezählt.
        bool ok = outText.Contains("✓ Demo.Tests::RunsThreeTimes")
            && outText.Contains("✓ Demo.Tests::CounterIsThree")
            && outText.Contains("✓ Demo.Tests::RunsHere")
            && outText.Contains("⊘ Demo.Tests::SkippedHere — übersprungen: nicht kompatibel mit linux")
            && outText.Contains("3 bestanden, 0 fehlgeschlagen, 1 übersprungen (3 gesamt).")
            && exit == 0;
        return Check("Repeat + SkipOnOs", ok, "war: '" + outText + "' Fehler: '" + errText + "'");
    }

    private static bool TestAccessError()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Secret
                {
                    private int value = 5;
                }

                public class Program
                {
                    public static void Main()
                    {
                        Secret g = new Secret();
                        // Zugriff auf ein privates Feld einer fremden ClassInfo:
                        Console.WriteLine(g.value);
                    }
                }
            }
            """;
        var (success, diag, _) = TestHost.Compile(source);
        return Check("Kompilierung muss fehlschlagen", !success)
            && Check("Diagnose erwähnt Zugriff", diag.Items.Any(d => d.Message.Contains("value")), "");
    }

    // ---- Kleine Helper ----

    private static bool Check(string name, bool condition, string detail = "")
    {
        if (!condition) Console.WriteLine($"    ✗ {name} — {detail}");
        return condition;
    }

    private static bool Fail(string name, DiagnosticBag diag)
    {
        Console.WriteLine($"    ✗ {name}:");
        foreach (string line in diag.FormatAll()) Console.WriteLine("      " + line);
        return false;
    }

    private static bool Fail(string name, string detail)
    {
        Console.WriteLine($"    ✗ {name} — {detail}");
        return false;
    }
}
