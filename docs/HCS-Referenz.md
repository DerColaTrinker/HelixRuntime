# HCS – Sprachreferenz (Version 1)

HCS (**H**elix-**C**#) ist eine kompilierte Sprache im Stil von C# 1.0.
Dateien enden auf `.hx`. Diese Referenz beschreibt den Umfang von Version 1
und verweist auf bewusste Einschränkungen.

---

## Programmstruktur

```hx
using System;                    // Namespace-Import (optional)
namespace Demo                   // Namensraum (auch dateiweit: "namespace Demo;")
{
    public class Program         // Klassen liegen in Dateien unter src/
    {
        public static void Main()   // Einstiegspunkt einer Anwendung
        {
            Console.WriteLine("Hallo, Helix!");
        }
    }
}
```

- `Main` muss `static` sein; Rückgabe `void` oder `int` (int wird zum Exit-Code).
- Alternativ `Main(string[] args)` – die Programmargumente nach `--`.
- Pro Datei mehrere Klassen und Namespaces sind erlaubt; verschachtelte
  Klassen gibt es (noch) nicht.

## Typen

| Typ | Beschreibung |
|---|---|
| `byte` | 8-Bit-Unsigned (0–255), wird in Arithmetik zu `int` befördert |
| `int` | 32-Bit-Ganzzahl (Überlauf unchecked) |
| `long` | 64-Bit-Ganzzahl, Literale mit `L`-Suffix (`9000000000L`) |
| `float` | Alias für `double` (v1: 64-Bit) |
| `double` | 64-Bit-Gleitpunkt (IEEE 754) |
| `char` | Einzelnes Unicode-Zeichen (`'a'`, `'\\n'`) |
| `bool` | `true` / `false` |
| `string` | Unveränderliche Unicode-Zeichenkette |
| `object` | Basistyp aller Werte (Klassen, Arrays, Primitives) |
| `void` | Kein Wert (nur als Methodenrückgabetyp) |
| `T[]` | 1-dimensionales Array, z. B. `int[]`, `string[]`, `Tier[]` |

Implizite Umwandlungen: `byte → int → long → double`, `char → int`,
Primitives/Klassen zu `object`. Zurück braucht es einen Cast: `(int)obj`,
`(Katze)obj` (bricht mit `InvalidCastException`) oder die Probe `obj is Typ`.

### struct — unveränderliche Wertetypen

```hx
public struct Punkt
{
    public int X { get; }        // nur get – kein set (immutable)
    public Punkt(int x, int y) { this.X = x; this.Y = y; }
}
```

Structs sind unveränderlich (`null` nicht möglich, implizit `sealed`,
Felder implizit `readonly`) und erben von `System.ValueType`. Wert-Gleichheit
kommt über überladene Operatoren (`==`/`!=`).

### enum und generische Klassen

```hx
public enum Farbe { Rot, Grün, Blau }
List<int> zahlen = new List<int>();            // reifizierte Generics
Dictionary<string, int> alter = new Dictionary<string, int>();
```

## Klassen und Modifier

```hx
public class Hund : Tier          // Vererbung (einfach)
{
    // ---- Felder ----
    private string name;
    public static int anzahl = 0; // statisches Feld mit Literal-Initialisierer
    public const int max = 100;   // Compilezeit-Konstante (int/bool/string)
    public readonly string id;    // nur im Konstruktor schreibbar

    // ---- Konstruktoren ----
    public Hund(string name) : base(name)   // expliziter Basiskonstruktor
    {
        this.name = name;
    }

    static Hund() { ... }         // statischer Konstruktor (".cctor"), wird
                                  // vor dem ersten Zugriff auf die Klasse ausgeführt

    // ---- Methoden ----
    public virtual string Laut() { return "Wuff"; }          // überschreibbar
    public override string Laut() { return "Wau"; }          // Überschreibung
    public static int Helfer(int x) { return x * 2; }        // statisch
    public abstract void Tun();                              // nur in abstract-Klassen
    public extern void Native();                             // Runtime-Intrinsic (BCL)

    // ---- Properties ----
    public string Name { get; set; }                  // Auto-Property
    public int Alter
    {
        get { return this.alter; }
        set { this.alter = value; }                   // "value" ist impliziter Parameter
    }
    public object this[int index]                     // Indexer
    {
        get { return ...; }
        set { ... = value; }
    }
}
```

**Klassen-Modifier:** `public`, `internal` (Standard), `abstract`,
`sealed`, `static`.

**Member-Modifier:** `public`, `private` (Standard), `internal`,
`protected`, `static`, `virtual`, `override`, `abstract`, `sealed`,
`readonly`, `const`, `extern`.

Regeln, die der Compiler prüft: Überschatten ohne `override` ist verboten;
`abstract` nur in `abstract`-Klassen; `sealed` nur mit `override`; `static`
kann nicht `virtual` sein; statische Klassen haben nur statische Member.

## Anweisungen

```hx
int x = 5;                        // lokale Deklaration (auch ohne Initialwert)
x = x + 1;  x += 2;  x++;  x--;   // Zuweisung, kombiniert, Postfix
if (x > 0) { ... } else { ... }
while (x > 0) { ... }
for (int i = 0; i < 10; i++) { ... }   // break / continue funktionieren
return wert;
throw new MeineAusnahme("Grund");
try { ... } catch (Typ name) { ... } catch { ... }   // finally: später
```

## Ausdrücke (Rangfolge, stark bindend zuerst)

1. Postfix: `a.b`, `a[i]`, `a(...)`, `a++`, `a--`
2. Unär: `-x`, `!x`
3. `* / %`
4. `+ -` (mit Strings: Verkettung, `+` ruft `ToString()` auf)
5. `< > <= >=`
6. `== !=` (Wertvergleich bei int/bool/string, sonst Referenz)
7. `&&` und `||` (mit Kurzschlussauswertung)
8. `cond ? a : b`
9. Zuweisung `= += -= *= /= %=` (rechtsassoziativ)

Objekterzeugung: `new Hund("Bello")`, `new int[10]`, `new int[] { 1, 2, 3 }`.

## Delegates — Methoden als Werte

```hx
public delegate int Rechner(int a, int b);     // Signatur-Typ (auch generisch)

Rechner add = Werkzeuge.Addiere;               // Methodengruppe -> Delegat
int r = add(2, 3);                             // Aufruf
Rechner sub = instanz.Subtrahiere;             // Instanzmethode: Empfänger wird festgehalten
Rechner leer = null;
if (leer == null) { ... }
```

Delegates sind Referenztypen; sie können als Parameter übergeben werden
(Callbacks) und in Arrays/Listen abgelegt werden. `NewDelegate` erzeugt,
`CallDelegate` ruft auf (Dispatch zur Laufzeit über die echte Methode).

### Basisklasse System.Delegate

Jede delegate-Deklaration erbt implizit von `System.Delegate` (wie in .NET).
Auf Delegat-Werten stehen damit folgende Member zur Verfügung:

| Member | Bedeutung |
|---|---|
| `GetName()` | Name der Ziel-Methode (`add.GetName()` → `"Addiere"`) |
| `GetTarget()` | Empfänger einer Instanzmethode; `null` bei statischen |
| `ToString()` | `"delegate: Methodenname"` |
| `is System.Delegate` | Typprobe: true für jeden Delegat-Wert |

### In der BCL vordefiniert (System)

| Delegat | Signatur | Beispiel |
|---|---|---|
| `Action` | `void ()` | `Action m = App.Meldung; m();` |
| `Action<T>` | `void (T)` | `Action<string> d = Console.WriteLine; d("Hi");` |
| `Action<T1, T2>` | `void (T1, T2)` | Paare verarbeiten |
| `Func<TResult>` | `TResult ()` | Fabriken |
| `Func<T, TResult>` | `TResult (T)` | `Func<int, int> f = App.Verdopple; f(21);` |
| `Func<T1, T2, TResult>` | `TResult (T1, T2)` | `Func<int, int, int> sum = App.Addiere;` |

Damit lassen sich Callback-Muster ausdrücken (wie in .NET):

```hx
public static void FuerJedes(List<string> liste, Action<string> aktion)
{
    for (int i = 0; i < liste.Count; i++) { aktion(liste[i]); }
}
FuerJedes(namen, App.Drucke);
```

## Generische Methoden

```hx
public static T Max<T>(T a, T b)
{
    return a > b ? a : b;                      // dynamisch: int/long/double/string
}

Max(3, 7)          // Inferenz: T = int
Max<double>(1, 2)  // explizite Typargumente
```

Der Rumpf wird **einmal** kompiliert; die VM ist dynamisch getypt, daher
entscheidet der Laufzeitwert über Arithmetik/Vergleich. Auf Typparameter-
Werten sind nur `System.Object`-Member möglich (v1: `ToString`, `Equals`,
`GetType`). `new T()`, `(T)x` und `is T` sind nicht erlaubt.

## String-Interpolation

```hx
string name = "Welt";
int alter = 42;
Console.WriteLine($"Hallo {name}, du bist {alter} Jahre alt");
Console.WriteLine($"Summe: {1 + 2 + 3}");       // beliebige Ausdrücke
Console.WriteLine($"Klammern: {{name}}");        // {{ }} -> literale Klammern
```

`$"..."` wird zur Kompilierzeit in Verkettung übersetzt
(`"Hallo " + name + ...`); die Konvertierung nicht-stringlicher Werte
übernimmt die Laufzeit (wie bei `+`).

## Eingebaute Member

**string** (Empfänger): `Length`, `Substring(i)`, `Substring(i, l)`,
`ToUpper()`, `ToLower()`, `Contains(s)`, `IndexOf(s)`, `Replace(a, b)`,
`Trim()`, `StartsWith(s)`, `EndsWith(s)`, `Split(trenner)` → `string[]`;
statisch: `String.IsNullOrEmpty(s)`.
**int** (statisch): `int.Parse(text)` (bricht mit `FormatException`).
**Arrays**: `Length` (lesend).

## Basisklassenbibliothek (Auszug)

- `System.Object`: `ToString()`, `Equals(other)`, `GetType()` → `System.Type`
- `System.Console`: `WriteLine`, `Write`, `ReadLine`
- `System.Math`: `Abs`, `Min`, `Max`
- `System.GC`: `Collect()`
- `System.Convert`: `ToString(int)`, `ToInt32(string)`
- `System.Environment`: `Exit(code)`
- `System.Exception` + `NullReferenceException`, `DivideByZeroException`,
  `IndexOutOfRangeException`, `InvalidCastException`, `InvalidOperationException`,
  `FormatException`, `ArgumentOutOfRangeException`
- `System.Collections.ArrayList`: dynamische Liste mit `Add`, `Count`,
  Indexer, `Contains`, `RemoveAt`, `Clear`

## Reflection — Packages inspizieren

Kompilierte Dateien heißen in Helix **Packages** (in .NET: Assemblys).
Jedes Package (.hxa) enthält die vollständigen Metadaten aller Typen und
Member – Reflection liest sie über die BCL (`System.Reflection`):

```hx
using System.Reflection;

// Das laufende Package inspizieren:
Package ich = Package.Current();
TypeInfo t = ich.FindType("Demo.Punkt");
Console.WriteLine(t.IsStruct);              // true
Console.WriteLine(t.GetBaseTypeName());     // "System.ValueType"

// Member lesen:
TypeInfo app = ich.FindType("Demo.App");
foreach (MethodInfo m in app.GetMethods())
{
    if (m.IsPublic && !m.IsStatic) { Console.WriteLine(m.GetName()); }
}
PropertyInfo p = app.GetProperty(0);
Console.WriteLine(p.HasGetter);

// Ein FREMDES Package laden – nur zum Inspizieren:
Package fremd = Package.LoadPackage("libs/core.lib.hxa");
TypeInfo liste = fremd.FindType("System.Collections.List<T>");
Console.WriteLine(liste.GetInterfaceName(0));
```

**Wichtig:** `LoadPackage` lädt ein Package ausschließlich zum Lesen der
Metadaten. Es wird **nicht** in das Archiv-Set der VM aufgenommen – die
Typen sind im laufenden Programm nicht ausführbar und der Ausführungs-
kontext bleibt unverändert (keine Typkonflikte, kein Seiteneffekt).

### Die Reflection-Klassen

| Klasse | Inhalt |
|---|---|
| `Package` | `LoadPackage`, `Current`, `GetName`, `GetVersion`, `GetPath`, `GetTypeCount`, `GetTypeName`, `FindType` |
| `TypeInfo` | Name/Flags/Basis, Felder, Methoden, Properties, Interfaces (`GetMethods()` etc. als Arrays) |
| `MethodInfo` | `GetName`, `GetReturnTypeName`, `GetParameterCount`, `GetParameterTypeName`, Flags (`IsPublic`, `IsStatic`, `IsVirtual`, …) |
| `FieldInfo` | `GetName`, `GetTypeName`, Flags (`IsPublic`, `IsStatic`, `IsReadOnly`, `IsConst`) |
| `PropertyInfo` | `GetName`, `GetTypeName`, Flags (`IsPublic`, `IsStatic`, `HasGetter`, `HasSetter`) |

Die Flags-Getter lesen Bitmasken (dokumentiert in den BCL-Dateien); da HCS
(noch) keine bitweisen Operatoren kennt, prüfen die Wrapper Bits per
Arithmetik: `(flags / bit) % 2 == 1`.

## Bewusst nicht in v1

Pointer/unsafe, Events (kommen später über die BCL), generische
Typparameter mit Constraints, `new T()` / `(T)x` / `is T` in generischen
Methoden, `using`-Blöcke/`IDisposable`, Threading. Die Roadmap steht in
[PLAN.md](PLAN.md).
