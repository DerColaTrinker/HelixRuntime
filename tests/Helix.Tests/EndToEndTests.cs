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
        tests.Add(("ArrayList (Collections)", TestArrayList));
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
        tests.Add(("Generische Methoden (Inferenz + explizit)", TestGenerischeMethoden));
        tests.Add(("Delegates (Methoden als Werte)", TestDelegates));
        tests.Add(("BCL-Delegates (Action, Func)", TestBclDelegates));
        tests.Add(("System.Delegate Basisklasse (GetName/GetTarget)", TestSystemDelegateBasisklasse));
        tests.Add(("Reflection (Packages inspizieren)", TestReflection));
        tests.Add(("Exception.StackTrace (Fangstelle)", TestExceptionStackTrace));
        tests.Add(("Bitweise Operatoren (& | ^ ~ << >>)", TestBitwiseOperators));
        tests.Add(("Stream-System (Memory/Text/Binary)", TestStreamSystem));
        tests.Add(("Span<T> (sichere Puffer-Sichten)", TestSpanViews));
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
                public class Tier
                {
                    private string name;

                    public Tier(string name)
                    {
                        this.name = name;
                    }

                    // Auto-Property (mit Schreibzugriff von außen).
                    public int Alter { get; set; }

                    public string Name
                    {
                        get { return this.name; }
                    }

                    public virtual string Laut()
                    {
                        return "...";
                    }

                    public override string ToString()
                    {
                        return this.Name + " sagt " + this.Laut();
                    }
                }

                public class Hund : Tier
                {
                    public Hund(string name) : base(name)
                    {
                    }

                    public override string Laut()
                    {
                        return "Wuff";
                    }

                    public string StelleFest()
                    {
                        return base.Laut();
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Tier t = new Tier("Katze");
                        Hund h = new Hund("Bello");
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
        string expected = "3\nKatze sagt ...\nBello sagt Wuff\nBello sagt Wuff\n...\n";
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
                        int[] zahlen = new int[] { 5, 3, 8, 1 };
                        int summe = 0;
                        for (int i = 0; i < zahlen.Length; i = i + 1)
                        {
                            summe = summe + zahlen[i];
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
                public class MeineFehler : Exception
                {
                    public MeineFehler(string nachricht) : base(nachricht)
                    {
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        try
                        {
                            throw new MeineFehler("etwas ist passiert");
                        }
                        catch (MeineFehler f)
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
                            int zahl = (int)o;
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
        string source = """
            using System;
            using System.Collections;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        ArrayList liste = new ArrayList();
                        liste.Add("a");
                        liste.Add("b");
                        liste.Add("c");
                        Console.WriteLine(liste.Count);
                        Console.WriteLine(liste[1]);
                        liste[1] = "B";
                        Console.WriteLine(liste[1]);
                        Console.WriteLine(liste.Contains("c"));
                        Console.WriteLine(liste.Contains("z"));
                        liste.RemoveAt(0);
                        Console.WriteLine(liste.Count);
                        Console.WriteLine(liste[0]);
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

                        int zahl = int.Parse("42");
                        Console.WriteLine(zahl + 1);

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
                public class Zaehler
                {
                    public static int Instanzen = 0;
                    public const int Max = 100;
                    public readonly string name;

                    public Zaehler(string name)
                    {
                        this.name = name;
                        Instanzen = Instanzen + 1;
                    }
                }

                public static class Helfer
                {
                    public static int Verdopple(int x)
                    {
                        return x * 2;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        new Zaehler("a");
                        new Zaehler("b");
                        Console.WriteLine(Zaehler.Instanzen);
                        Console.WriteLine(Zaehler.Max);
                        Console.WriteLine(Helfer.Verdopple(21));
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
                public class Tier
                {
                    public virtual string Name()
                    {
                        return "Tier";
                    }
                }

                public class Katze : Tier
                {
                    public override string Name()
                    {
                        return "Katze";
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        object o = new Katze();
                        Console.WriteLine(o is Tier);
                        Console.WriteLine(o is Katze);
                        Console.WriteLine(o is string);

                        if (o is Katze)
                        {
                            Katze k = (Katze)o;
                            Console.WriteLine(k.Name());
                        }

                        object text = "Hallo";
                        string s = (string)text;
                        Console.WriteLine(s);

                        try
                        {
                            Tier t = new Tier();
                            Katze k2 = (Katze)t;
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
        string expected = "true\ntrue\nfalse\nKatze\nHallo\nungültiger Cast\n";
        return Check("Exit-Code 0", exit == 0, errText)
            && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
    }

    private static bool TestGarbageCollection()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Ballast
                {
                    private int wert;
                    private string text;

                    public Ballast(int wert)
                    {
                        this.wert = wert;
                        this.text = "Ballast " + wert;
                    }

                    public int GetWert()
                    {
                        return this.wert;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Viele Objekte erzeugen und wieder verwerfen – zwingt den
                        // Mark-and-Sweep-GC mehrfach zum Arbeiten.
                        for (int i = 0; i < 20000; i = i + 1)
                        {
                            Ballast b = new Ballast(i);
                        }

                        GC.Collect();
                        GC.Collect();

                        // Ein behaltenes Objekt muss den GC überleben.
                        Ballast behalten = new Ballast(12345);
                        for (int i = 0; i < 5000; i = i + 1)
                        {
                            Ballast b = new Ballast(i);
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
                public class Mappe
                {
                    private object[] daten = new object[4];

                    public object this[int index]
                    {
                        get { return this.daten[index]; }
                        set { this.daten[index] = value; }
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Mappe m = new Mappe();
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
        // 1) Schreibzugriff von außen -> Fehler ("schreibgeschützt").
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
        if (!Check("Meldung erwähnt schreibgeschützt", diag1.Items.Any(d => d.Message.Contains("schreibgeschützt")), "")) return false;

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

                        int[] zahlen = new int[] { 3, 1, 2 };
                        zahlen[0] += 10;
                        Console.WriteLine(zahlen[0]);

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
                public class Spur
                {
                    public static string Text = "";
                }

                public class Program
                {
                    public static void Normal()
                    {
                        try { Spur.Text = Spur.Text + "A"; }
                        finally { Spur.Text = Spur.Text + "B"; }
                        Spur.Text = Spur.Text + "C";
                    }

                    public static int MitReturn()
                    {
                        try { return 1; }
                        finally { Spur.Text = Spur.Text + "R"; }
                    }

                    public static void MitAusnahme()
                    {
                        try { throw new Exception("boom"); }
                        finally { Spur.Text = Spur.Text + "F"; }
                    }

                    public static void MitBreak()
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            try { if (i == 1) { break; } }
                            finally { Spur.Text = Spur.Text + "S" + i; }
                        }
                    }

                    public static void Main()
                    {
                        Normal();
                        Console.WriteLine(Spur.Text);
                        Spur.Text = "";
                        Console.WriteLine(MitReturn());
                        Console.WriteLine(Spur.Text);
                        Spur.Text = "";
                        try { MitAusnahme(); }
                        catch (Exception f) { Console.WriteLine(f.Message); }
                        Console.WriteLine(Spur.Text);
                        MitBreak();
                        Console.WriteLine(Spur.Text);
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
                public enum Farbe
                {
                    Rot,
                    Gruen = 5,
                    Blau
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

                        Farbe f = Farbe.Gruen;
                        Console.WriteLine((int)f);
                        Console.WriteLine(f == Farbe.Gruen);
                        f = (Farbe)6;
                        switch (f)
                        {
                            case Farbe.Rot:
                                Console.WriteLine("rot");
                                break;
                            case Farbe.Blau:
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
                public class Vektor
                {
                    public int X { get; set; }
                    public int Y { get; set; }

                    public Vektor(int x, int y)
                    {
                        this.X = x;
                        this.Y = y;
                    }

                    public static Vektor operator +(Vektor a, Vektor b)
                    {
                        return new Vektor(a.X + b.X, a.Y + b.Y);
                    }

                    public static bool operator ==(Vektor a, Vektor b)
                    {
                        return a.X == b.X && a.Y == b.Y;
                    }

                    public static bool operator !=(Vektor a, Vektor b)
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
                        Vektor a = new Vektor(1, 2);
                        Vektor b = new Vektor(10, 20);
                        Vektor c = a + b;
                        Console.WriteLine(c);
                        Console.WriteLine(a == b);
                        Console.WriteLine(a == new Vektor(1, 2));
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
                public class Rechner
                {
                    public static int Summe(params int[] werte)
                    {
                        int summe = 0;
                        for (int i = 0; i < werte.Length; i++)
                        {
                            summe = summe + werte[i];
                        }
                        return summe;
                    }

                    public static string Gruss(string name, string gruss = "Hallo", bool ruft = false)
                    {
                        string text = gruss + ", " + name + "!";
                        if (ruft) { text = text + "!!!"; }
                        return text;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Console.WriteLine(Rechner.Summe());
                        Console.WriteLine(Rechner.Summe(1, 2, 3));
                        Console.WriteLine(Rechner.Summe(10, 20, 30, 40));
                        Console.WriteLine(Rechner.Gruss("Anna"));
                        Console.WriteLine(Rechner.Gruss("Ben", "Hi"));
                        Console.WriteLine(Rechner.Gruss("Cleo", "Hola", true));

                        System.Collections.ArrayList liste = new System.Collections.ArrayList();
                        liste.Add(5);
                        liste[0] += 100;
                        Console.WriteLine(liste[0]);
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
                public interface IBewegbar
                {
                    string Bewege();
                }

                public class Auto : IBewegbar
                {
                    public string Bewege() { return "wrum"; }
                }

                public class Schiff : IBewegbar
                {
                    public string Bewege() { return "tör"; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        IBewegbar b = new Auto();
                        Console.WriteLine(b.Bewege());
                        b = new Schiff();
                        Console.WriteLine(b.Bewege());
                        Console.WriteLine(b is IBewegbar);
                        Console.WriteLine(b is Auto);

                        ArrayList liste = new ArrayList();
                        liste.Add(new Auto());
                        liste.Add(new Schiff());
                        foreach (IBewegbar fahrzeug in liste)
                        {
                            Console.WriteLine(fahrzeug.Bewege());
                        }

                        int[] zahlen = new int[] { 10, 20, 30 };
                        foreach (int z in zahlen)
                        {
                            Console.WriteLine(z);
                        }

                        foreach (int z in zahlen)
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
                        List<int> zahlen = new List<int>();
                        zahlen.Add(10);
                        zahlen.Add(20);
                        zahlen.Add(30);
                        Console.WriteLine(zahlen.Count);
                        Console.WriteLine(zahlen[1]);
                        zahlen[1] = 25;
                        Console.WriteLine(zahlen[1]);
                        Console.WriteLine(zahlen.Contains(30));
                        foreach (int z in zahlen)
                        {
                            Console.WriteLine(z);
                        }

                        List<string> worte = new List<string>();
                        worte.Add("Hallo");
                        worte.Add("Helix");
                        foreach (string w in worte)
                        {
                            Console.WriteLine(w);
                        }

                        List<Person> leute = new List<Person>();
                        leute.Add(new Person("Anna"));
                        leute.Add(new Person("Ben"));
                        foreach (Person p in leute)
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

                        Dictionary<int, string> vorwahl = new Dictionary<int, string>();
                        vorwahl.Add(30, "Wien");
                        vorwahl.Add(89, "München");
                        Console.WriteLine(vorwahl[89]);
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
            using System.Collections.Generic;

            namespace Demo
            {
                public class Program
                {
                    public static void Main()
                    {
                        // List<T> implementiert IEnumerable<T>.
                        List<int> zahlen = new List<int>();
                        zahlen.Add(1);
                        zahlen.Add(2);
                        zahlen.Add(3);

                        // Über das Interface nutzen (virtueller Aufruf).
                        System.Collections.Generic.IEnumerable<int> aufzaehlbar = zahlen;
                        System.Collections.Generic.IEnumerator<int> enumerator = aufzaehlbar.GetEnumerator();
                        while (enumerator.MoveNext())
                        {
                            Console.WriteLine(enumerator.Current);
                        }

                        // foreach nutzt die generische Version automatisch.
                        foreach (int z in zahlen)
                        {
                            Console.WriteLine("f:" + z);
                        }

                        // Generic interface als Parametertyp.
                        Console.WriteLine(Counte(zahlen));
                    }

                    public static int Counte(System.Collections.Generic.IEnumerable<int> quelle)
                    {
                        int anzahl = 0;
                        foreach (int item in quelle)
                        {
                            anzahl++;
                        }
                        return anzahl;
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
                        int zufall = Random.NextMax(100);
                        Console.WriteLine(zufall >= 0 && zufall < 100);

                        // File IO
                        string pfad = "/tmp/helix_test_output.txt";
                        File.WriteAllText(pfad, "eins\nzwei");
                        Console.WriteLine(File.Exists(pfad));
                        string inhalt = File.ReadAllText(pfad);
                        Console.WriteLine(inhalt == "eins\nzwei");
                        string[] zeilen = File.ReadAllLines(pfad);
                        Console.WriteLine(zeilen.Length);
                        Console.WriteLine(zeilen[0]);
                        File.Delete(pfad);
                        Console.WriteLine(File.Exists(pfad));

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
                public enum Farbe { Rot, Gruen, Blau }

                public class Program
                {
                    public static void Main()
                    {
                        // Wertetyp: Zuweisung kopiert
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
                        int[] zahlen = new int[] { 5, 3, 8, 1, 9 };
                        Array.Sort(zahlen);
                        Console.WriteLine(zahlen[0]);
                        Console.WriteLine(zahlen[4]);
                        Console.WriteLine(Array.IndexOf(zahlen, 8));
                        Array.Reverse(zahlen);
                        Console.WriteLine(zahlen[0]);

                        string[] namen = new string[] { "Cleo", "Anna", "Ben" };
                        Array.Sort(namen);
                        Console.WriteLine(namen[0]);
                        Array.Reverse(namen);
                        Console.WriteLine(namen[0]);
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
                public struct Punkt
                {
                    public int X { get; }
                    public int Y { get; }

                    public Punkt(int x, int y)
                    {
                        this.X = x;
                        this.Y = y;
                    }

                    public static Punkt operator +(Punkt a, Punkt b)
                    {
                        return new Punkt(a.X + b.X, a.Y + b.Y);
                    }

                    public static bool operator ==(Punkt a, Punkt b)
                    {
                        return a.X == b.X && a.Y == b.Y;
                    }

                    public static bool operator !=(Punkt a, Punkt b)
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
                        Punkt a = new Punkt(1, 2);
                        Punkt b = new Punkt(1, 2);

                        // Operator-Überladung
                        Punkt c = a + b;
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
                        string datum = jetzt.ToDateString();
                        Console.WriteLine(datum.Length == 10);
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

                        // Methodenaufrufe
                        Console.WriteLine($"Groß: {name.ToUpper()}");

                        // Escapes: {{ }} und \n
                        Console.WriteLine($"Klammern: {{name}}");
                        Console.WriteLine($"Zeile1\nZeile2: {alter}");

                        // bool und char
                        bool aktiv = true;
                        char zeichen = 'X';
                        Console.WriteLine($"Aktiv: {aktiv}, Zeichen: {zeichen}");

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

    private static bool TestGenerischeMethoden()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Werkzeuge
                {
                    // Inferenz: T wird aus den Argumenten abgeleitet.
                    public static T Max<T>(T a, T b)
                    {
                        return a > b ? a : b;
                    }

                    // Mehrere Typparameter.
                    public static string Paar<T, U>(T a, U b)
                    {
                        return "(" + a + ", " + b + ")";
                    }

                    // T in lokaler Variable + ToString (dynamisch).
                    public static string Text<T>(T wert)
                    {
                        string s = wert.ToString();
                        return s;
                    }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Inferenz: int, double, string
                        Console.WriteLine(Werkzeuge.Max(3, 7));
                        Console.WriteLine(Werkzeuge.Max(2.5, 1.5));
                        Console.WriteLine(Werkzeuge.Max("Apfel", "Banane"));

                        // Explizite Typargumente
                        Console.WriteLine(Werkzeuge.Max<int>(10, 20));

                        // Mehrere Typparameter
                        Console.WriteLine(Werkzeuge.Paar(1, "zwei"));

                        // ToString auf Typparameter-Wert
                        Console.WriteLine(Werkzeuge.Text(99));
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
                public delegate int Rechner(int a, int b);

                public class Werkzeuge
                {
                    public static int Addiere(int a, int b) { return a + b; }
                    public static int Multipliziere(int a, int b) { return a * b; }
                    public int Subtrahiere(int a, int b) { return a - b; }
                }

                public class Program
                {
                    // Delegat als Parameter (Callback).
                    public static int Anwenden(Rechner r, int a, int b)
                    {
                        return r(a, b);
                    }

                    public static void Main()
                    {
                        // Methodengruppe -> Delegat (statisch)
                        Rechner add = Werkzeuge.Addiere;
                        Console.WriteLine(add(2, 3));

                        // Delegat als Argument (Callback)
                        Console.WriteLine(Anwenden(add, 10, 20));
                        Console.WriteLine(Anwenden(Werkzeuge.Multipliziere, 6, 7));

                        // Instanzmethode als Delegat (Empfänger wird festgehalten)
                        Werkzeuge w = new Werkzeuge();
                        Rechner sub = w.Subtrahiere;
                        Console.WriteLine(sub(10, 4));

                        // null-Prüfung
                        Rechner leer = null;
                        Console.WriteLine(leer == null);

                        // Delegat im Array
                        Rechner[] liste = new Rechner[] { Werkzeuge.Addiere, Werkzeuge.Multipliziere };
                        Console.WriteLine(liste[0](7, 1));
                        Console.WriteLine(liste[1](7, 1));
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
                    public static void Meldung()
                    {
                        Console.WriteLine("Hallo");
                    }

                    public static void Drucke(string text)
                    {
                        Console.WriteLine("Ausgabe: " + text);
                    }

                    public static int Verdopple(int x)
                    {
                        return x * 2;
                    }

                    // Callbacks mit BCL-Delegates
                    public static void FuehreAus(Action aktion)
                    {
                        aktion();
                    }

                    public static void FuerJedes(List<string> liste, Action<string> aktion)
                    {
                        for (int i = 0; i < liste.Count; i++)
                        {
                            aktion(liste[i]);
                        }
                    }

                    public static List<int> Abbilden(List<int> quelle, Func<int, int> funktion)
                    {
                        List<int> ziel = new List<int>();
                        for (int i = 0; i < quelle.Count; i++)
                        {
                            ziel.Add(funktion(quelle[i]));
                        }
                        return ziel;
                    }

                    public static void Main()
                    {
                        // Action (nicht generisch)
                        Action meldung = App.Meldung;
                        meldung();

                        // Action<T> (generisch)
                        Action<string> drucke = App.Drucke;
                        drucke("generisch");

                        // Func<T, TResult>
                        Func<int, int> verdoppeln = App.Verdopple;
                        Console.WriteLine(verdoppeln(21));

                        // Callback
                        FuehreAus(meldung);

                        // Action<string> ueber Liste
                        List<string> namen = new List<string>();
                        namen.Add("Anna");
                        namen.Add("Ben");
                        FuerJedes(namen, App.Drucke);

                        // Func<int, int> als Map ueber Liste
                        List<int> zahlen = new List<int>();
                        zahlen.Add(1);
                        zahlen.Add(2);
                        List<int> verdoppelt = Abbilden(zahlen, App.Verdopple);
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


    private static bool TestSystemDelegateBasisklasse()
    {
        string source = """
            using System;

            namespace Demo
            {
                public delegate int Rechner(int a, int b);

                public class Werkzeuge
                {
                    public static int Addiere(int a, int b) { return a + b; }
                    public int ZieheAb(int a, int b) { return a - b; }
                }

                public class Program
                {
                    public static void Main()
                    {
                        Werkzeuge w = new Werkzeuge();

                        Rechner add = Werkzeuge.Addiere;
                        Rechner ziehe = w.ZieheAb;

                        // GetName: Name der Ziel-Methode
                        Console.WriteLine(add.GetName());
                        Console.WriteLine(ziehe.GetName());

                        // GetTarget: null bei statisch, Empfänger bei Instanz
                        Console.WriteLine(add.GetTarget() == null);
                        Console.WriteLine(ziehe.GetTarget() != null);

                        // ToString
                        Console.WriteLine(add.ToString());

                        // is System.Delegate (Basisklasse aller Delegates)
                        Console.WriteLine(add is System.Delegate);

                        // Aufruf weiterhin
                        Console.WriteLine(add(2, 3));
                        Console.WriteLine(ziehe(10, 4));
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);
        var (exit, outText, errText) = TestHost.Run(archive!);
        string expected = "Addiere\nZieheAb\ntrue\ntrue\ndelegate: Addiere\ntrue\n5\n6\n";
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
                public struct Punkt
                {
                    public int X { get; }
                    public Punkt(int x) { this.X = x; }
                }

                public enum Farbe { Rot, Gruen }

                public class App
                {
                    public int Zaehler;
                    private int geheim;
                    public string Name { get; }
                    public int Breite { get; set; }

                    public int Verdopple(int x) { return x * 2; }
                    public static int Addiere(int a, int b) { return a + b; }
                }

                public class Program
                {
                    public static void Main(string[] args)
                    {
                        // Das laufende Package inspizieren.
                        Package ich = Package.Current();
                        Console.WriteLine(ich.GetName() == "Tests" || ich.GetName().Length > 0);

                        TypeInfo punkt = ich.FindType("Demo.Punkt");
                        Console.WriteLine(punkt.IsStruct);
                        Console.WriteLine(punkt.GetBaseTypeName());

                        Console.WriteLine(ich.FindType("Demo.Farbe").IsEnum);
                        Console.WriteLine(ich.FindType("Demo.App").IsClass);

                        // Member-Details von App
                        TypeInfo app = ich.FindType("Demo.App");
                        Console.WriteLine(app.GetFieldCount());        // Zaehler, geheim, Name-Backing, Breite-Backing
                        Console.WriteLine(app.GetProperties().Length); // Name, Breite

                        PropertyInfo breite = app.GetProperty(1);
                        Console.WriteLine(breite.GetName());
                        Console.WriteLine(breite.HasGetter);
                        Console.WriteLine(breite.HasSetter);

                        // Methoden per Name suchen (Reihenfolge im Archiv ist nicht garantiert).
                        MethodInfo addiere = null;
                        MethodInfo[] alle = app.GetMethods();
                        for (int i = 0; i < alle.Length; i++)
                        {
                            if (alle[i].GetName() == "Addiere") { addiere = alle[i]; }
                        }
                        Console.WriteLine(addiere.IsStatic);
                        Console.WriteLine(addiere.GetParameterCount());
                        Console.WriteLine(addiere.GetParameterTypeName(0));
                        Console.WriteLine(addiere.GetReturnTypeName());

                        // Ein fremdes Package laden (die eigene .hxa-Datei neu
                        // von der Festplatte) – nur zum Inspizieren.
                        Package fremd = Package.LoadPackage(args[0]);
                        Console.WriteLine(fremd.FindType("Demo.Punkt").IsStruct);
                        Console.WriteLine(fremd.FindType("Demo.NichtVorhanden") == null);
                    }
                }
            }
            """;
        var (success, diag, archive) = TestHost.Compile(source);
        if (!success) return Fail("Kompilierung fehlgeschlagen", diag);

        // Das Archiv als Datei ablegen, damit LoadPackage es laden kann.
        string pfad = Path.Combine(Path.GetTempPath(), "helix-refl-" + Guid.NewGuid().ToString("N") + ".hxa");
        File.WriteAllBytes(pfad, archive!);
        try
        {
            var (exit, outText, errText) = TestHost.Run(archive!, new[] { pfad });
            string expected = "true\ntrue\nSystem.ValueType\ntrue\ntrue\n4\n2\nBreite\ntrue\ntrue\ntrue\n2\nint\nint\ntrue\ntrue\n";
            return Check("Exit-Code 0", exit == 0, errText)
                && Check("Ausgabe", outText == expected, "war: '" + outText + "'");
        }
        finally
        {
            File.Delete(pfad);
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
                            // Der Trace gehört zum Ausnahme-Objekt:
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
                        Console.WriteLine(z1);                 // Erste Zeile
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

                        // ---- Breitenkonvertierung: long-Arithmetik ----
                        long wert = 0;
                        wert = wert + 9000000000L;
                        Console.WriteLine(wert);               // 9000000000
                        wert = wert - 1;
                        Console.WriteLine(wert);               // 8999999999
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
                // Span<T> als Klassenfeld (gemanagter Cursor; in .NET wäre
                // dafür Memory<T> nötig — der GC verfolgt hier überall).
                public class PufferHalter
                {
                    private Span<byte> sicht;
                    private int position;

                    public PufferHalter(byte[] daten)
                    {
                        this.sicht = new Span<byte>(daten);
                        this.position = 0;
                    }

                    public byte Hole()
                    {
                        byte b = this.sicht[this.position];
                        this.position = this.position + 1;
                        return b;
                    }

                    public int Rest { get { return this.sicht.Length - this.position; } }
                }

                public class Program
                {
                    public static void Main()
                    {
                        // Dereferenzieren + Schreiben durch die Sicht
                        int[] zahlen = new int[] { 10, 20, 30, 40, 50 };
                        Span<int> s = new Span<int>(zahlen);
                        Span<int> p = s.Slice(2);
                        Console.WriteLine(p[0]);           // 30
                        p = p.Slice(2);                    // "p += 2"
                        Console.WriteLine(p[0]);           // 50
                        p[0] = 99;                         // schreibt ins Basis-Array
                        Console.WriteLine(zahlen[4]);      // 99

                        // Bereichsfehler sind garantiert
                        try { p[1] = 1; Console.WriteLine("kein Fehler"); }
                        catch (IndexOutOfRangeException) { Console.WriteLine("Index-Fehler"); }
                        try { s.Slice(3, 5); Console.WriteLine("kein Fehler"); }
                        catch (IndexOutOfRangeException) { Console.WriteLine("Slice-Fehler"); }

                        // Fill / IndexOf / CopyTo / ToArray
                        s.Slice(0, 3).Fill(7);
                        Console.WriteLine(zahlen[0]);      // 7
                        Console.WriteLine(s.IndexOf(40));  // 3
                        Span<int> ziel = new Span<int>(new int[2]);
                        s.Slice(3, 2).CopyTo(ziel);
                        Console.WriteLine(ziel[0]);        // 40
                        Console.WriteLine(s.ToArray().Length);  // 5

                        // ReadOnlySpan: nur lesend, für Text
                        ReadOnlySpan<int> lesend = s.AlsNurLesen();
                        Console.WriteLine(lesend[3]);      // 40
                        ReadOnlySpan<char> text = new ReadOnlySpan<char>("Hä".ToCharArray());
                        Console.WriteLine(text.Length);    // 2
                        Console.WriteLine(text.Slice(1)[0]);  // ä

                        // Binär-Parsing: [2 Bytes Länge][Nutzdaten]
                        byte[] raw = new byte[] { 0, 2, 65, 66, 99 };
                        Span<byte> puffer = new Span<byte>(raw);
                        int laenge = (puffer[0] << 8) | puffer[1];
                        Span<byte> daten = puffer.Slice(2, laenge);
                        Console.WriteLine(daten[0]);       // 65
                        Console.WriteLine(daten[1]);       // 66
                        Console.WriteLine(daten.Length);   // 2

                        // Cursor über ein Klassenfeld
                        PufferHalter halter = new PufferHalter(raw);
                        Console.WriteLine(halter.Hole());  // 0
                        Console.WriteLine(halter.Rest);    // 4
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

    private static bool TestAccessError()
    {
        string source = """
            using System;

            namespace Demo
            {
                public class Geheim
                {
                    private int zahl = 5;
                }

                public class Program
                {
                    public static void Main()
                    {
                        Geheim g = new Geheim();
                        // Zugriff auf ein privates Feld einer fremden Klasse:
                        Console.WriteLine(g.zahl);
                    }
                }
            }
            """;
        var (success, diag, _) = TestHost.Compile(source);
        return Check("Kompilierung muss fehlschlagen", !success)
            && Check("Diagnose erwähnt Zugriff", diag.Items.Any(d => d.Message.Contains("zahl")), "");
    }

    // ---- Kleine Helfer ----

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
