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
