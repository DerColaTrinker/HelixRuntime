# HCS – Sprachreferenz

HCS (**H**elix-**C**#) ist eine kompilierte, statisch getypte Sprache im Stil
von C# 1.0 – erweitert um reifizierte Generics, Interfaces, Delegates,
structs und Reflection. Quelldateien enden auf `.hx`.

Diese Referenz beschreibt den vollen Sprachumfang. Für Tools und
Projektstruktur siehe [CLI.md](CLI.md), für die Innenseite des Systems
[ARCHITEKTUR.md](ARCHITEKTUR.md).

---

## Inhaltsverzeichnis

1. [Erstes Programm](#erstes-programm)
2. [Lexikalisches](#lexikalisches)
3. [Programmstruktur](#programmstruktur)
4. [Typen](#typen)
5. [Span — sichere Puffer-Sichten](#span--sichere-puffer-sichten)
6. [var — lokale Typ-Inferenz](#var--lokale-typ-inferenz)
7. [Operatoren und Konvertierungen](#operatoren-und-konvertierungen)
8. [? — Nullable-Annotationen](#?--nullable-annotationen)
9. [?? und ?. — Null-coalescing und Null-conditional](#??-und-.--null-coalescing-und-null-conditional)
10. [out und ref — Parameter mit Rückgabe-Effekt](#out-und-ref--parameter-mit-rückgabe-effekt)
11. [is-Muster — Typprüfung mit Variable](#is-muster--typprüfung-mit-variable)
12. [Variablen und Konstanten](#variablen-und-konstanten)
13. [Operatoren](#operatoren)
14. [Anweisungen](#anweisungen)
15. [Arrays](#arrays)
16. [Klassen](#klassen)
17. [Vererbung und Polymorphie](#vererbung-und-polymorphie)
18. [struct — unveränderliche Wertetypen](#struct--unveränderliche-wertetypen)
19. [enum](#enum)
20. [Interfaces](#interfaces)
21. [Generics](#generics)
22. [Delegates](#delegates)
23. [Lambdas — anonyme Funktionen](#lambdas--anonyme-funktionen)
23. [yield — Iteratoren](#yield--iteratoren)
24. [Ausdrucksbäume — Expression<T>](#ausdrucksbäume--expressiont)
25. [Erweiterungsmethoden — extension class](#erweiterungsmethoden--extension-class)
26. [JSON — JsonReader und JsonWriter](#json--jsonreader-und-jsonwriter)
27. [Netzwerk — Sockets, TcpClient, TcpListener, HttpClient](#netzwerk--sockets-tcpclient-tcplistener-httpclient)
28. [String-Interpolation](#string-interpolation)
29. [Ausnahmen](#ausnahmen)
30. [using — Ressourcen automatisch freigeben](#using--ressourcen-automatisch-freigeben)
31. [Wert- und Referenzsemantik](#wert-und-referenzsemantik)
32. [Basisklassenbibliothek (BCL)](#basisklassenbibliothek-bcl)
33. [Reflection](#reflection)
34. [Bewusst nicht in v1](#bewusst-nicht-in-v1)

---

## Erstes Programm

```hx
using System;

namespace Hallo
{
    public class Program
    {
        public static void Main()
        {
            Console.WriteLine("Hallo, Helix!");
        }
    }
}
```

Kompilieren und ausführen:

```bash
helix build          # erzeugt bin/Hallo.hxa
helix run bin/Hallo.hxa
```

## Lexikalisches

### Kommentare

```hx
// Zeilenkommentar bis zum Zeilenende.

/*
   Blockkommentar,
   über mehrere Zeilen.
*/
```

### Bezeichner

Buchstaben, Ziffern und `_`, nicht mit einer Ziffer beginnend.
Groß-/Kleinschreibung ist signifikant.

### Schlüsselwörter

```
namespace  using       class  struct  delegate  enum  interface
public  private  internal  protected  static  virtual  override
abstract  sealed  readonly  const  extern  params  get  set
this  base  new  if  else  while  do  for  foreach  in
switch  case  default  return  break  continue
throw  try  catch  finally  is
void  int  long  float  byte  double  char  bool  string  object
true  false  null
```

### Literale

| Art | Beispiele |
|---|---|
| `int` | `42`, `-7` |
| `long` | `9000000000L` (Suffix `L`) |
| `double` | `3.14`, `2.0`, `1e10` |
| `char` | `'a'`, `'\n'`, `'\t'`, `'\\'`, `'\''`, `'0'` |
| `string` | `"Text"`, mit Escapes wie bei `char` |
| Interpoliert | `$"Hallo {name}"` (siehe [unten](#string-interpolation)) |
| `bool` | `true`, `false` |
| `null` | `null` (nur Referenztypen) |

## Programmstruktur

```hx
using System;                        // Namespace-Import (optional, mehrfach)
using System.Collections;

namespace Demo                       // Namensraum, auch verschachtelt
{                                    // oder dateiweit: "namespace Demo;"
    public class Program { ... }
    public struct Point { ... }      // mehrere Typen pro Datei erlaubt
    public enum Color { ... }
    public delegate int Calculator(int a, int b);
}

namespace Demo.Unterpaket            // Punkte im Namen
{
    public class Helfer { ... }
}
```

**Einstiegspunkt:** `Main` muss `static` sein.

- `static void Main()` – ohne Programmargumente
- `static int Main()` – der Rückgabewert wird zum Exit-Code
- `static void Main(string[] args)` – `args` enthält alles nach dem
  Trenner `--` auf der Kommandozeile

## Typen

### Primitive Typen

| Typ | Beschreibung | Bereich/Format |
|---|---|---|
| `byte` | 8-Bit-Unsigned | 0–255 |
| `int` | 32-Bit-Ganzzahl | −2³¹…2³¹−1, Überlauf unchecked |
| `long` | 64-Bit-Ganzzahl | −2⁶³…2⁶³−1, Literale mit `L` |
| `float` | Alias für `double` (v1) | 64-Bit IEEE 754 |
| `double` | 64-Bit-Gleitpunkt | IEEE 754, Division durch 0 → ±∞ |
| `char` | Einzelnes UTF-16-Zeichen | `'\u0000'…'\uFFFF'` |
| `bool` | Wahrheitswert | `true` / `false` |
| `string` | Unveränderliche Zeichenkette | UTF-16 |
| `object` | Basistyp aller Werte | Klassen, Arrays, Primitives |
| `void` | Kein Wert | nur als Rückgabetyp |

Die .NET-Namen sind **Aliase derselben Typen** (wie in C#): `Int32` =
`int`, `Int64` = `long`, `Double` = `double`, `Char` = `char`,
`Boolean` = `bool`, `Byte` = `byte`, `String` = `string`. Operatoren,
Casts und Member verhalten sich genau wie bei den Schlüsselwörtern
(`Int32.Parse("42")`, `l.ToString()`); ein gleichnamiger Nutzertyp hat
Vorrang vor dem Alias.

### Implizite und explizite Umwandlungen

```
byte ──▶ int ──▶ long ──▶ double        (implizit, verlustfrei/erweiternd)
char ──▶ int ──▶ long ──▶ double        (implizit)
byte ──▶ int                            (implizit)
alle   ──▶ object                       (implizit, "Boxing" der Primitives)
```

Zurück braucht es einen **Cast** oder eine **Typprobe**:

```hx
object o = 42;
int x = (int)o;              // bricht mit InvalidCastException, wenn falsch
if (o is int) { ... }        // Typprobe -> bool
```

Bei `int → byte` prüft v1 den Bereich nicht (Dokumentation folgt).

### Arrays

```hx
int[] zahlen = new int[10];                  // 10 × 0
string[] namen = new string[] { "Anna", "Ben" };
int n = zahlen.Length;                       // Länge (nur lesend)
int erstes = zahlen[0];                      // Index ab 0
zahlen[0] = 99;
```

Initialisierer brauchen immer die explizite Form `new Typ[] { … }` (die
C#-Kurzform `{ 1, 2, 3 }` ohne `new` gibt es nicht).

Index außerhalb des Bereichs → `IndexOutOfRangeException`.

## Span — sichere Puffer-Sichten

`Span<T>` ist "Pointer-Arithmetik ohne Pointer": eine bereichsgeprüfte
Sicht `(Array, Start, Länge)` auf ein bestehendes Array — **keine Kopie**.
Adressen existieren nicht; der GC hält das Basis-Array am Leben, solange
die Sicht existiert. Sichten dürfen in Feldern und Collections abgelegt
werden.

```hx
int[] zahlen = new int[] { 10, 20, 30, 40, 50 };
Span<int> s = new Span<int>(zahlen);
Span<int> p = s.Slice(2);            // p "zeigt" auf zahlen[2]
Console.WriteLine(p[0]);             // 30        (entspricht *p)
p = p.Slice(2);                      // "p += 2"
Console.WriteLine(p[0]);             // 50
p[0] = 99;                           // schreibt ins Basis-Array
Console.WriteLine(zahlen[4]);        // 99

Span<int> fenster = s.Slice(1, 3);   // Länge begrenzen
// fenster[5] -> IndexOutOfRangeException (garantiert)

s.Slice(0, 3).Fill(7);               // Bereich befüllen
s.Slice(3, 2).CopyTo(ziel);          // Bereich kopieren
ReadOnlySpan<int> lesend = s.AsReadOnly();   // nur-lesende Sicht (keine Kopie)

// Praxis: binäres Parsing ohne Kopien
Span<byte> puffer = new Span<byte>(raw);
int laenge = (puffer[0] << 8) | puffer[1];
Span<byte> daten = puffer.Slice(2, laenge);    // in die Nutzdaten "springen"
```

**Übersetzungstabelle** (roher Pointer → Span):

| Pointer-Konzept | Span-Äquivalent | Sicherheit |
|---|---|---|
| `&arr[i]` | `new Span<T>(arr, i, arr.Length - i)` | Start geprüft |
| `*p` | `s[0]` | Bounds-Check |
| `p += n` / `p++` | `s = s.Slice(n)` | prüft `n ≤ Length` |
| `*p = x` | `s[0] = x` | Bounds-Check |
| `memcpy` | `quelle.CopyTo(ziel)` | beidseitig geprüft |
| `memset` | `s.Fill(wert)` | nur innerhalb der Sicht |

Eigenschaften: Sichten teilen die Daten (zero-copy), `Slice` validiert
`start + length ≤ Length`, `ReadOnlySpan<T>` hat nur einen get-Indexer
(für Text: `new ReadOnlySpan<char>(text.ToCharArray())`).

## var — lokale Typ-Inferenz

`var` leitet den Typ einer lokalen Variable vom Initializer ab — der
Code bleibt typsicher, nur wird der Name nicht doppelt geschrieben:

```hx
var zahl = 42;                    // int
var text = "Helix";               // string
var liste = new List<int>();      // List<int>
var person = new Person("Anna");  // Person
var zahlen = new int[] { 1, 2 };  // int[]

for (var i = 0; i < 10; i++) { ... }
foreach (var zeile in zeilen) { ... }
```

Regeln (wie in C#):
- Nur lokale Variablen, `for`- und `foreach`-Köpfe — **nicht** für
  Felder, Parameter oder Rückgaben
- Genau ein Declarator mit Initializer nötig (HX2188)
- Keine Lambda-Ausdrücke als Initializer (kein natürlicher Typ — HX2190;
  gib den Delegattyp explizit an)
- `var x = null;` lehnt der Compiler ab (kein Typ ableitbar — HX2191)

## Operatoren und Konvertierungen

Operatoren werden mit der C#-Syntax direkt im Typ deklariert — der
Compiler übersetzt sie in op_-Methoden (op_Addition, op_Equality, …):

```hx
public static Fracht operator +(Fracht a, Fracht b) { ... }
public static Fracht operator *(Fracht a, int faktor) { ... }
public static bool operator ==(Fracht a, Fracht b) { ... }
public static bool operator !=(Fracht a, Fracht b) { return !(a == b); }
public static Paket operator <<(Paket p, int n) { ... }
public static Paket operator &(Paket a, Paket b) { ... }
```

Unterstützt: `+ - * / % == != < > <= >= << >> & | ^ ~ ++ --`
(`&&`/`||` werden kurzgeschlossen und sind nicht überladbar).
Überladene Operatoren haben Vorrang vor den eingebauten Formen; der
linke Operandentyp wird zuerst durchsucht, dann der rechte.

**Implizite und explizite Konvertierungen** folgen derselben Syntax:

```hx
public static implicit operator Fracht(int kilogramm)   // automatische Umwandlung
public static explicit operator double(Fracht f)        // nur per Cast
```

- **implicit**: wird automatisch angewendet — bei Zuweisungen,
  Argumenten und Rückgaben (`Fracht f = 125;`)
- **explicit**: nur bei Casts (`(double)fracht`) — nutzerdefinierte
  Konvertierungen haben Vorrang vor den eingebauten Formen
- Pro Typpaar eine Konvertierung; die Methode ist statisch mit genau
  einem Parameter

## ? — Nullable-Annotationen

Das `?`-Suffix kennzeichnet Null-Zulässigkeit ausdrücklich — nur für
Referenz-Typen (Klassen, Interfaces, Arrays, `string`); Wertetypen
(`int?`, structs) werden mit HX2192 abgelehnt. In dieser Version ist
die Annotation deklarativ: Null-Zulässigkeit ist in HCS ohnehin die
Norm für Referenz-Typen, das `?` macht sie sichtbar und reserviert die
Syntax für spätere Null-Analysen.

```hx
string? vielleicht = null;        // ausdrücklich nullable
Person? gefunden = Suche(name);   // null, wenn nicht gefunden
List<int>? cache = null;          // auch generische Typen
int[]? feld = null;               // auch Arrays
```

## ?? und ?. — Null-coalescing und Null-conditional

```hx
string? name = null;
Console.WriteLine(name ?? "standard");    // "standard" — links ist null
name = "Anna";
Console.WriteLine(name ?? "standard");    // "Anna" — links ist gesetzt

Console.WriteLine(person?.Name);          // null, wenn person null ist
person?.Begruessen();                     // Aufruf nur bei non-null
var laenge = person?.Name.Length;         // Ketten: jede Stufe kann null liefern
```

- `??` liefert den rechten Wert, wenn links `null` ist (der linke
  Ausdruck wird nur einmal ausgewertet; Kurzschluss)
- `?.` liefert `null`, wenn der Empfänger `null` ist — für Felder,
  Properties und Methoden-Aufrufe; Ketten brechen bei der ersten `null`
  ab
- `?.` ist nur für Referenz-Typen sinnvoll; das Ergebnis kann `null`
  sein (für Wertetypen wäre eine `?`-Annotation nötig — die gibt es
  nicht)

## out und ref — Parameter mit Rückgabe-Effekt

out/ref-Parameter geben Werte an den Aufrufer zurück. Der Compiler
desugart sie über eine `OutRef<T>`-Box (die VM bleibt unberührt):

```hx
public static int DivisionMitRest(int dividend, int divisor, out int rest)
{
    int quotient = dividend / divisor;
    rest = dividend - quotient * divisor;
    return quotient;
}

int quotient = DivisionMitRest(17, 5, out int rest);   // Inline-Deklaration
DivisionMitRest(20, 6, out r);                          // bestehende Variable
Verdopple(ref wert);                                    // ref: lesen + schreiben
```

- **out**: die Methode schreibt den Wert; der Aufrufer liest ihn nach
  dem Aufruf (der vorherige Wert der Variable ist egal)
- **ref**: wie out, aber die Methode darf den Anfangswert lesen (der
  Aufrufer muss initialisieren — der Compiler initialisiert die Box
  mit dem aktuellen Wert)
- Inline-Deklarationen (`out int x`, `out var x`) und bestehende
  Variablen (`out x`) sind beide erlaubt; das Ziel muss eine lokale
  Variable sein
- `out`/`ref` für Felder, Properties, Arrays-Elemente und Parameter von
  Delegaten werden in dieser Version nicht unterstützt

## is-Muster — Typprüfung mit Variable

`is` prüft den Typ und bindet den gecasteten Wert an eine Variable im
Then-Zweig:

```hx
if (form is Kreis k)
{
    Console.WriteLine(k.Radius);
}
else
{
    // k ist hier nicht sichtbar
}
```

Nur in `if`-Bedingungen; `while`/`for` mit Mustern und `is not`
kommen später.

## Variablen und Konstanten

```hx
int x = 5;                    // lokale Variable mit Initialwert
int y;                        // ohne Initialwert (Standardwert des Typs)
x += 2;  x -= 1;  x *= 3;  x /= 2;  x %= 4;   // kombinierte Zuweisung
x++;  x--;                    // Postfix-Inkrement/Dekrement
```

Feld-Modifier in Klassen: `readonly` (nur im Konstruktor schreibbar),
`const` (Compilezeit-Konstante, nur `int`/`bool`/`string` mit Literal).

## Operatoren

Nach Rangfolge (stark bindend zuerst):

| Stufe | Operatoren | Bemerkung |
|---|---|---|
| 1 (Postfix) | `a.b` `a[i]` `a(...)` `a++` `a--` | Member, Index, Aufruf |
| 2 (Unär) | `-x` `!x` `~x` | Vorzeichen, Negation, bitweises Nicht |
| 3 | `*` `/` `%` | int-Division schneidet ab; `x/0` auf int → Ausnahme, auf double → ±∞ |
| 4 | `+` `-` | `+` auf Strings: Verkettung (konvertiert jeden Operanden via `ToString`) |
| 5 | `<<` `>>` | Verschiebung; `>>` signenerhaltend; Breite wird maskiert (int & 31, long & 63) |
| 6 | `<` `>` `<=` `>=` `is` | Zahlen; String-Vergleich lexikalisch |
| 7 | `==` `!=` | Wertvergleich bei Primitives/Strings, Referenzvergleich sonst |
| 8 | `&` | bitweises Und (Ganzzahlen: int, long, byte, char) |
| 9 | `^` | bitweises Xor |
| 10 | `\|` | bitweises Oder |
| 11 | `&&` `\|\|` | **Kurzschlussauswertung** |
| 12 | `cond ? a : b` | Ternärer Operator |
| 13 | `= += -= *= /= %=` | Zuweisung (rechtsassoziativ) |

**Bitweise Operatoren** (wie in C#): `&`, `|`, `^`, `~` verknüpfen
Ganzzahlen bitweise — `byte`/`char` werden zu `int` befördert, `long`
bleibt `long`. `<<`/`>>` verschieben Bits (Ergebnistyp folgt dem linken
Operanden). Typisches Muster:

```hx
int flags = 0;
flags = flags | 4;          // Bit 2 setzen
if ((flags & 4) != 0) { ... }   // Bit prüfen
flags = flags & ~4;         // Bit 2 löschen
```

Achtung Rangfolge: `==` bindet STÄRKER als `&` (wie in C#) — Klammern
nicht vergessen: `(flags & 4) != 0`.

**Operator-Überladung** für eigene Typen (statisch, public, Paar `==`/`!=`):

```hx
public static Point operator +(Point a, Point b) { return new Point(a.X + b.X, a.Y + b.Y); }
public static bool operator ==(Point a, Point b) { return a.X == b.X && a.Y == b.Y; }
public static bool operator !=(Point a, Point b) { return !(a == b); }
```

## Anweisungen

### Bedingung und Schleifen

```hx
if (x > 0) { ... } else if (x == 0) { ... } else { ... }

while (x > 0) { ... }                    // Kopfgesteuert

do { ... } while (x > 0);                // Fußgesteuert (Rumpf läuft min. 1×)

for (int i = 0; i < 10; i++) { ... }     // Zählschleife

foreach (int z in zahlen) { ... }        // Arrays und IEnumerable<T>
foreach (KeyValuePair<string, int> eintrag in alter) { ... }
```

`break` verlässt Schleife/`switch`, `continue` springt zum nächsten Durchlauf.

### switch

```hx
switch (befehl)                          // int, char, string und enum
{
    case "start":
        Start();
        break;                           // kein Durchfallen
    case "stop":
    case "halt":                         // zusammengefasste Fälle
        Stopp();
        break;
    default:
        Unbekannt();
        break;
}
```

### try / catch / finally

```hx
try
{
    Riskant();
}
catch (FormatException f)
{
    Console.WriteLine("Zahl? " + f.Message);
}
catch                                     // alles andere
{
    Console.WriteLine("Anderer Fehler");
}
finally
{
    // läuft IMMER: nach return, nach break, nach throw
    Aufräumen();
}
```

## Arrays

Siehe [Typen](#arrays). Ergänzend die Utility-Klasse `System.Array`
(statisch, für Arrays von Primitives und Strings):

```hx
int[] z = { 3, 1, 2 };
Array.Sort(z);                       // aufsteigend sortieren
int pos = Array.IndexOf(z, 2);       // Index suchen (-1 wenn fehlend)
Array.Reverse(z);                    // Reihenfolge umdrehen
```

## Klassen

```hx
public class Dog : Animal                       // Vererbung (einfach)
{
    // ---- Felder ----
    private string name;                       // instanz (privat = Standard)
    public static int anzahl = 0;              // statisch, Literal-Initialisierer
    public const int max = 100;                // Compilezeit-Konstante
    public readonly string id;                 // nur im Konstruktor schreibbar

    // ---- Konstruktoren ----
    public Dog(string name) : base(name)      // Basiskonstruktor aufrufen
    {
        this.name = name;
    }

    static Dog()                              // statischer Konstruktor:
    {                                          // läuft einmal VOR dem ersten
        anzahl = 0;                            // Zugriff auf die Klasse
    }

    // ---- Methoden ----
    public virtual string Laut() { return "Wuff"; }   // überschreibbar
    public override string Laut() { return "Wau"; }   // Überschreibung
    public static int Helfer(int x) { return x * 2; } // statisch
    public abstract void Tun();                       // nur in abstract-Klassen
    public extern void Native();                      // Runtime-Intrinsic (BCL)

    // Generische Methode (siehe Generics)
    public static T Max<T>(T a, T b) { return a > b ? a : b; }

    // ---- Properties ----
    public string Titel { get; set; }                  // Auto-Property
    public string Name { get; }                        // get-only (readonly)
    public int Alter
    {
        get { return this.alter; }
        set { this.alter = value; }                    // "value" = impliziter Parameter
    }

    // ---- Indexer ----
    public object this[int index]
    {
        get { return this.daten[index]; }
        set { this.daten[index] = value; }
    }
}
```

**Klassen-Modifier:** `public`, `internal` (Standard), `abstract`,
`sealed`, `static` (enthält nur statische Member, z. B. `System.Console`),
`test` (alle Methoden sind automatisch Unit-Tests).

**Member-Modifier:** `public`, `private` (Standard), `internal`,
`protected`, `static`, `virtual`, `override`, `abstract`, `sealed`,
`readonly`, `const`, `extern`, `test` (Unit-Test-Methode).

**Optionale Parameter und params:**

```hx
public static int Summe(params int[] werte) { ... }          // beliebig viele
Summe();  Summe(1);  Summe(1, 2, 3);

public static void Gruß(string name, string gruss = "Hallo") // Default-Wert
Gruß("Anna");               // "Hallo Anna"
```

## Vererbung und Polymorphie

```hx
public class Animal
{
    public virtual string Laut() { return "..."; }
}

public class Dog : Animal
{
    public override string Laut() { return "Wuff"; }   // Pflicht bei Überschatten
}

Animal animal = new Dog();
t.Laut();                    // "Wuff" – dynamischer Dispatch ab der
                             // Laufzeitklasse (keine vtable, Suche per Name+Signatur)
```

Regeln, die der Compiler prüft:

- Überschatten ohne `override` ist ein Fehler (HX2037).
- `abstract`-Member nur in `abstract`-Klassen; dort kein Rumpf.
- `sealed override` beendet die Überschreibbarkeit.
- `static` kann nicht `virtual`/`override`/`abstract` sein.
- Konstruktoren: implizit `: base()` bzw. explizit `: base(args)`.
- `base.Methode()` ruft die Basisklassen-Implementierung (nicht-virtuell).
- `this` ist nur in Instanz-Kontext verfügbar.

Typproben und Umwandlungen:

```hx
if (animal is Dog) { ... }
Dog dog = (Dog)animal;       // InvalidCastException, wenn kein Dog
```

## struct — unveränderliche Wertetypen

```hx
public struct Point
{
    public int X { get; }              // NUR get – set ist ein Compile-Fehler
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
}
```

Eigenschaften von structs:

- **Immutable by default** – Properties sind nur `get`, Felder implizit `readonly`
- `null` ist nicht möglich (Wertetyp, Compiler prüft)
- Implizit `sealed` (keine Vererbung), Basisklasse ist `System.ValueType`
- Wert-Gleichheit über überladene Operatoren (`==`/`!=`)
- Unveränderliche Objekte können sicher geteilt werden – deshalb keine
  Copy-on-Assignment (wie .NET-Strings)

## enum

```hx
public enum Color { Rot, Gruen, Blau }        // Werte 0, 1, 2
public enum Status { Neu = 10, Offen = 20 }   // explizite Werte

Color c = Color.Green;
if (f == Color.Green) { ... }

switch (f)
{
    case Color.Red:  ... break;
    case Color.Green: ... break;
    default: ... break;
}
```

enums sind Wertetypen (erben von `System.Enum` → `System.ValueType`), ihr
Laufzeitwert ist ein `int`. `Color.Green.ToString()` liefert den Namen.

## Interfaces

```hx
public interface Form
{
    double Flaeche();                     // nur Signaturen
    string Name { get; }                  // Properties erlaubt
}

public interface Beweglich : Form { }     // Interface-Vererbung

public class Kreis : Form
{
    public double Flaeche() { return 3.14 * r * r; }
    public string Name { get { return "Kreis"; } }
}

Form f = new Kreis();                     // Interface-Typ als Variablen-Typ
foreach (Form element in formen) { ... }  // Interfaces in foreach
```

Der Compiler prüft, dass die Klasse ALLE Interface-Member implementiert.

**foreach-Protokoll:** eigene Sammlungen implementieren
`IEnumerable<T>`/`IEnumerator<T>` aus `System.Collections`
(`GetEnumerator()`, `MoveNext()`, `Current`).

## Generics

### Generische Klassen (reifiziert)

```hx
List<int> zahlen = new List<int>();                       // T = int
Dictionary<string, int> alter = new Dictionary<string, int>();
List<List<int>> matrix = new List<List<int>>();           // verschachtelt

public class Box<T>
{
    private T inhalt;
    public void Einlegen(T wert) { this.inhalt = wert; }
    public T Herausnehmen() { return this.inhalt; }
}
```

Generics sind **reifiziert**: `List<int>` und `List<string>` sind zur
Laufzeit echte, unterschiedliche Typen (keine Typlöschung wie in Java).
Der Compiler substituiert die Typparameter; die Runtime instanziiert
generische Definitionen aus fremden Packages zur Laufzeit.

### Generische Methoden

```hx
public static T Max<T>(T a, T b)
{
    return a > b ? a : b;
}

Max(3, 7)              // Inferenz: T = int
Max(2.5, 1.5)          // Inferenz: T = double
Max<string>("a", "b")  // explizite Typargumente
Pair<T, U>(1, "zwei")  // mehrere Typparameter
```

Der Rumpf wird **einmal** kompiliert – die VM ist dynamisch getypt,
daher entscheidet der Laufzeitwert über Arithmetik und Vergleich.
Einschränkungen für Typparameter-Werte (v1):

- Erlaubt: Operatoren (`+`, `<`, `==`, … — dynamisch), Weiterreichen,
  Rückgabe, `ToString()`/`Equals()`/`GetType()` (System.Object-Member)
- Nicht erlaubt: `new T()`, `(T)x`, `is T`, eigene Member (keine Constraints)

## Delegates

```hx
public delegate int Calculator(int a, int b);      // Signatur-Typ

Calculator add = Tools.Add;                // Methodengruppe -> Delegat
int r = add(2, 3);                              // Aufruf

Calculator sub = instance.Subtract;              // Instanzmethode: Empfänger
                                                // wird festgehalten
Calculator empty = null;
if (leer == null) { ... }

Calculator[] kette = new Calculator[] { Tools.Add, Tools.Multiply };
Console.WriteLine(kette[0](7, 1));
```

- Methodengruppen-Konvertierung prüft die Signatur (Parameter
  kontravariant, Rückgabe kovariant – wie in C#).
- Delegates sind Referenztypen; als Callback-Parameter, Felder,
  Array-Elemente nutzbar.
- **Events gibt es nicht** (bewusst) – delegate-Felder in der BCL decken
  das Muster ab.

### Basisklasse System.Delegate

Jede delegate-Deklaration erbt implizit von `System.Delegate`:

| Member | Bedeutung |
|---|---|
| `GetName()` | Name der Ziel-Methode (`add.GetName()` → `"Add"`) |
| `GetTarget()` | Empfänger einer Instanzmethode; `null` bei statischen |
| `ToString()` | `"delegate: Methodenname"` |
| `is System.Delegate` | `true` für jeden Delegat-Wert |

### In der BCL vordefiniert

| Delegat | Signatur | Beispiel |
|---|---|---|
| `Action` | `void ()` | `Action m = App.ShowMessage; m();` |
| `Action<T>` | `void (T)` | `Action<string> d = App.Print; d("Hi");` |
| `Action<T1, T2>` | `void (T1, T2)` | Paare verarbeiten |
| `Func<TResult>` | `TResult ()` | Fabriken |
| `Func<T, TResult>` | `TResult (T)` | `Func<int, int> f = App.DoubleValue; f(21);` |
| `Func<T1, T2, TResult>` | `TResult (T1, T2)` | `Func<int, int, int> sum = App.Add;` |

## Lambdas — anonyme Funktionen

Lambdas sind inline-Delegaten: `Parameter => Ausdruck` oder
`Parameter => { Anweisungen }`. Die Parametertypen kommen vom
**Delegat-Zieltyp** (typinferiert) oder werden explizit geschrieben.

```hx
Func<int, int> verdoppeln = x => x * 2;
Func<int, int, int> addiere = (a, b) => a + b;
Func<int, int, int> subtrahiere = (int a, int b) => a - b;   // explizite Typen

// Blockkörper mit Anweisungen und return
Func<int, int> fakultaet = n =>
{
    int ergebnis = 1;
    for (int i = 2; i <= n; i++) { ergebnis = ergebnis * i; }
    return ergebnis;
};

// Action (void) — auch als Anweisung inline nutzbar
Assert.Throws(() => Rechner.Divide(1, 0));
```

Regeln (v2.0 — erfassende Lambdas):
- Das Lambda braucht einen **Delegat-Zieltyp** (Variable, Parameter,
  Rückgabe) — daraus kommen Anzahl und Typen der Parameter
- Lambdas **erfassen äußere Variablen** — gelesene und geschriebene;
  Mutationen bleiben außen sichtbar (Closures im .NET-Stil)

```hx
int zaehler = 0;
Action erhoehen = () => { zaehler = zaehler + 1; };
erhoehen();
erhoehen();
Console.WriteLine(zaehler);               // 2 — Mutation ist sichtbar

int basis = 10;
Func<int, int> addiere = x => x + basis;  // Parameter + Capture gemischt
```

- Erfasste Variablen leben in einer compiler-generierten **Display-Klasse**
  (`__Closure_N`): das Lambda wird Instanz-Methode darauf, der Delegat
  hält die Instanz als Target. Mehrere Lambdas derselben Methode teilen
  sich die Variablen — auch über den Aufruf hinaus
- `this` wird mit erfasst: Lambdas in Instanz-Methoden können Instanz-
  Felder und -Methoden nutzen, als wären sie dort notiert
- Parameter der Umgebung sind erfassbar wie lokale Variablen
- Verschachtelte Lambdas teilen sich die Display-Klasse der Methode
- Nicht erlaubt: `base` im Lambda-Körper (Fehler HX2180) — nutze eine
  benannte Methode
- Der Compiler erzeugt eine versteckte Instanz-Methode (`<Lambda>N`) und
  einen Delegaten (`NewDelegate`) — zur Laufzeit identisch zu
  Methodengruppen

## yield — Iteratoren

Methoden mit `yield return` sind Iteratoren (Rückgabetyp
`IEnumerable<T>`/`IEnumerator<T>`): Der Rumpf läuft nicht beim Aufruf,
sondern Element für Element bei jeder Iteration — die VM friert den
Frame ein und setzt ihn beim nächsten `MoveNext` an derselben Stelle
fort. Beliebiger Kontrollfluss im Iterator funktioniert (foreach,
while, if — und `yield break` beendet vorzeitig):

```hx
public System.Collections.IEnumerable<int> Quadraten(int maximum)
{
    for (int i = 1; i <= maximum; i++)
    {
        yield return i * i;
    }
}

foreach (int q in Quadraten(5)) { Console.WriteLine(q); }
```

Die LINQ-Operationen `Where`, `Select`, `Take` und `Skip` sind
Iterator-Methoden — Ketten laufen in EINEM Durchlauf ohne Zwischenlisten,
und `First()`/`Take()` brechen früh ab. Wichtig: Der Rumpf läuft erst
bei der Iteration ("lazy") — `liste.Where(...)` führt noch nichts aus.
Materialisieren erfolgt über `ToList()`/`ToArray()` oder Terminal-
Operationen wie `Count()`/`First()`/`OrderBy(...)`.

## Ausdrucksbäume — Expression<T>

Wird ein Lambda an einen `Expression<T>` gebunden (Variable, Parameter
oder Rückgabe), übersetzt der Compiler es **nicht in Bytecode**, sondern
baut einen inspizierbaren **Ausdrucksbaum** aus BCL-Knoten
(`System.Linq.Expressions`) — wie in .NET. Der Körper wird trotzdem
vollständig typgeprüft: Der Baum ist daten, nicht Text.

```hx
using System.Linq.Expressions;

Expression<Func<int, bool>> f = x => x > 5 && x < 100;
LambdaExpression lam = f;

lam.NodeType == ExpressionType.Lambda;        // true
lam.Parameters.Length;                        // 1
lam.Parameters[0].Name;                       // "x"
BinaryExpression body = (BinaryExpression)lam.Body;
body.NodeType;                                // ExpressionType.AndAlso
body.Left;                                    // BinaryExpression (x > 5)

Console.WriteLine(ExpressionFormatter.Format(f));
// (x) => ((x > 5) && (x < 100))
```

**Knoten** (alle unveränderlich, Werte nur über Konstruktoren, lesbar
über Properties): `ParameterExpression` (Name), `ConstantExpression`
(Value), `BinaryExpression` (Left/Right, 19 Operatoren von `Add` bis
`BitXor`), `UnaryExpression` (Not/Negate/Convert), `ConditionalExpression`
(Ternär), `MemberExpression` (Felder/Properties), `CallExpression`
(Methode + Ziel + Argumente), `InvokeExpression` (Delegat-Aufrufe),
`IndexExpression` (Indexer), `NewExpression`, `NewArrayExpression`,
`TypeBinaryExpression` (`is`), `LambdaExpression` und `Expression<T>`
als Wurzel. `ExpressionFormatter.Format(...)` liefert die lesbare
Debug-Ansicht.

**Erfasste Variablen** erscheinen .NET-artig: als `MemberExpression`
über eine `ConstantExpression` der Display-Instanz
(`p.Alter > grenzwert` → `p.Alter > Display.grenzwert_3`); `this`-Zugriffe
ebenso. Mutations-Sichtbarkeit bleibt erhalten (die Constant trägt die
Display-Instanz, nicht den Wert).

**Compile():** `Compile()` übersetzt den Baum **einmal in HCS-Bytecode**
(das Laufzeit-Äquivalent zum LambdaCompiler in .NET, der per
Reflection.Emit IL erzeugt) und liefert einen aufrufbaren Delegaten —
danach läuft er mit voller VM-Performance:

```hx
Expression<Func<int, bool>> pruefung = x => x > 5 && x < 100;
Func<int, bool> istGueltig = pruefung.Compile();
istGueltig(10);          // true
istGueltig(3);           // false

int grenzwert = 30;
Expression<Func<int, bool>> filter = n => n > grenzwert;
Func<int, bool> gefiltert = filter.Compile();
gefiltert(50);           // true
grenzwert = 100;
gefiltert(50);           // false — erfasste Variablen bleiben live
```

**Grenzen in dieser Version:**
- Nur Ausdruckskörper (`x => x > 5`); Blockkörper werden mit HX2187
  abgelehnt
- Verschachtelte Lambda-Bäume (`Expression<Func<...>>` im Körper) werden
  noch nicht unterstützt
- Die Typparameter-Inferenz leitet `T` nicht aus Lambda-Körpern ab:
  `Test(x => x > 5)` braucht `Test<int>(x => x > 5)` (wie in C#)

## Erweiterungsmethoden — extension class

Erweiterungsmethoden fügen bestehenden Typen neue Instanz-Methoden hinzu,
ohne sie zu ändern. Die Klasse trägt den **Empfänger als Parameter am
Klassenkopf** (Primary-Constructor-Stil); die Methoden sehen ihn als
gewöhnliche Variable:

```hx
public extension class TextErweiterungen(string stg)
{
    /// Dreht den Text um.
    public string Umkehren()
    {
        string ergebnis = "";
        for (int i = stg.Length - 1; i >= 0; i--)
        {
            ergebnis = ergebnis + stg[i];
        }
        return ergebnis;
    }

    /// Zusätzliche Parameter sind normale Parameter.
    public string Wiederhole(int n)
    {
        string ergebnis = "";
        for (int i = 0; i < n; i++) { ergebnis = ergebnis + stg; }
        return ergebnis;
    }
}
```

```hx
// Nutzung — wie ein Instanz-Member:
Console.WriteLine("Helix".Umkehren());       // xileH
Console.WriteLine(name.Wiederhole(2));        // HelixHelix
```

Regeln:
- **`extension` impliziert statisch**: keine Instanzen, keine Felder,
  Properties oder Konstruktoren (Fehler HX2183–HX2185), keine
  Basisklasse (HX2181)
- **Öffentliche Methoden = Erweiterungen**: Der Compiler übersetzt
  `x.M(a, b)` zu einem statischen Aufruf `M(x, a, b)` (Empfänger =
  Parameter 0) — keine VM-Änderung
- **Private Methoden = statische Helfer** ohne Empfänger; sie tauchen
  nicht in der Extension-Suche auf
- **Generische Empfänger**: `extension class Sammlung<T>(List<T> liste)`
  — die Typparameter werden aus dem Empfänger-Typ abgeleitet, auch ohne
  explizite Angabe (`extension class Seq(IEnumerable<T> quelle)`)
- **Auffindbarkeit über `using`**: Die extension-Klasse muss per
  Namespace-Import oder eigener Namespace sichtbar sein
- **Instanz-Member gewinnen**: Eine echte Methode/Property des Typs
  schlägt die Erweiterung — kein Shadowing. Ausnahme: `liste.Count()`
  ruft die Erweiterungsmethode, obwohl eine `Count`-Property existiert
  (Properties sind keine Aufrufziele — wie in C#)
- **Auch auf Primitiven und Interfaces**: Empfänger kann `string`,
  `IEnumerable<T>` (→ System.Linq) oder jeder Klassentyp sein

## JSON — JsonReader und JsonWriter

JSON lesen und schreiben — komplett in HCS implementiert. Der Baum
besteht aus sechs Knoten-Typen unter `System.Json`; gelesen wird mit
Musterproben:

| Knoten | Inhalt | Musterprobe |
|---|---|---|
| `JsonNull` | `null` | `if (wert is JsonNull) { ... }` |
| `JsonBool` | `bool` | `if (wert is JsonBool b)` → `b.Value` |
| `JsonNumber` | `double` | `if (wert is JsonNumber n)` → `n.Value` |
| `JsonString` | `string` | `if (wert is JsonString s)` → `s.Value` |
| `JsonArray` | geordnete Liste | `if (wert is JsonArray a)` → `a[i]`, `a.Count`, foreach |
| `JsonObject` | Name-Wert-Paare | `if (wert is JsonObject o)` → `o["Name"]`, `o.ContainsKey(n)`, `o.Names()` |

### Lesen

```hx
JsonValue wert = JsonReader.Parse(text);          // FormatException bei ungültigem JSON
JsonValue sicher;
bool ok = JsonReader.TryParse(text, out sicher);  // false statt Ausnahme
```

Der Reader akzeptiert Leerraum überall, alle Escape-Sequenzen (`\n`,
`\t`, `\r`, `\"`, `\\`, `\/`, `\b`, `\f`, `\uXXXX`) und Zahlen mit
Exponent (`2.5e3`). Objekt-Member behalten ihre Einfüge-Reihenfolge.
Ungültiges JSON wirft eine `FormatException` mit Positionsangabe.
Zahlen sind `double` — Ganzzahlen jenseits von 2⁵³ verlieren
Genauigkeit (wie in JavaScript auch).

### Schreiben

```hx
string kompakt = JsonWriter.Write(wert);          // {"Name":"Anna","Alter":42}
string hübsch = JsonWriter.WriteIndented(wert);   // zwei Leerzeichen je Ebene
```

Ganzzahlige Zahlen erscheinen ohne Nachkommastellen (`42`, `3` — auch
für `3.0`), Zeichenketten bekommen alle nötigen Escapes, Nicht-ASCII
bleibt unberührt. `NaN`/`Infinity` werden abgelehnt (JSON kennt sie
nicht).

### Bauen und Ändern

```hx
JsonObject obj = new JsonObject();
JsonArray liste = new JsonArray();
liste.Add(new JsonNumber(1));
obj["Liste"] = liste;                    // set legt neu an oder ersetzt
obj["Liste"][0] = new JsonNumber(2);

foreach (string name in obj.Names())     // Einfüge-Reihenfolge
{
    Console.WriteLine(name);
}
```

`JsonArray` implementiert `IEnumerable<JsonValue>` — foreach und die
LINQ-Erweiterungen laufen direkt auf dem Array:

```hx
if (wert is JsonArray zahlen)
{
    var große = zahlen.Where(v => ((JsonNumber)v).Value > 100);
}
```

## Netzwerk — Sockets, TcpClient, TcpListener, HttpClient

TCP mit einem Blocking-Modell (passt zur single-threaded VM). Die VM
stellt nur rohe Socket-Intrinsics (Verbinden, Lauschen, Accept,
Senden, Empfangen über Handles) — alles Protokoll liegt in der BCL.

### Socket — die rohe Basis

```hx
Socket verbindung = Socket.Connect("127.0.0.1", 8080);   // wirft SocketException
Socket lauscher = Socket.Listen(0);                      // 0 = Port automatisch
int port = lauscher.LocalPort();
Socket verbunden = lauscher.Accept();                    // blockiert
int gesendet = verbindung.Send(daten, 0, daten.Length);
int gelesen = verbindung.Receive(puffer, 0, puffer.Length);  // 0 = Verbindung zu
verbindung.SetReceiveTimeout(5000);                      // ms, 0 = unbegrenzt
verbindung.Close();
```

### TcpClient und TcpListener

```hx
using (TcpClient client = new TcpClient("localhost", 8080))
{
    NetworkStream stream = client.GetStream();
    TextStreamWriter writer = new TextStreamWriter(stream);
    writer.WriteLine("Hallo");
    TextStreamReader reader = new TextStreamReader(stream);
    string? antwort = reader.ReadLine();
}

TcpListener server = new TcpListener(8080);   // Port 0 = automatisch
TcpClient client = server.AcceptTcpClient();  // blockiert
server.Stop();
```

Der `NetworkStream` ist ein vollwertiger `Stream` — Textleser/-schreiber
und rohe Byte-Aufrufe dürfen denselben Stream teilen (der Textleser liest
byte-weise ohne Vorausblick).

### HttpClient — HTTP/1.1 (GET und POST)

```hx
HttpResponse antwort = HttpClient.Get("http://localhost:8080/api");
Console.WriteLine(antwort.StatusCode);          // 200
Console.WriteLine(antwort.ReasonPhrase);        // "OK"
Console.WriteLine(antwort.GetHeader("Content-Type"));
Console.WriteLine(antwort.Body);                // UTF-8 dekodiert
Console.WriteLine(antwort.BodyBytes.Length);    // roh

HttpResponse echo = HttpClient.Post("http://localhost:8080/echo",
    "application/json", "{\"name\":\"Anna\"}");
```

Gelesen werden Antworten mit `Content-Length`, **chunked**
Transfer-Encoding und ohne Längenangabe (bis zur Verbindungsschließung).
Jede Anfrage baut ihre eigene Verbindung auf und schließt sie
(`Connection: close`); Fehler werfen `SocketException`. Nur
`http://`-URLs (kein TLS in dieser Version).

## String-Interpolation

```hx
string name = "Welt";
int alter = 42;
Console.WriteLine($"Hallo {name}, du bist {alter} Jahre alt");
Console.WriteLine($"Summe: {1 + 2 + 3}");        // beliebige Ausdrücke
Console.WriteLine($"Methode: {name.ToUpper()}");
Console.WriteLine($"Klammern: {{name}}");        // {{ }} -> literale Klammern
```

`$"..."` wird zur Kompilierzeit in Verkettung übersetzt; nicht-stringliche
Werte konvertiert die Laufzeit (identisch zu `+`).

Nützliche string-Member: `Length`, `Substring(i)`, `Substring(i, l)`,
`ToUpper()`, `ToLower()`, `Contains(s)`, `IndexOf(s)`, `Replace(a, b)`,
`Trim()`, `StartsWith(s)`, `EndsWith(s)`, `Split(trenner)` → `string[]`,
Indexer `s[i]`; statisch `String.IsNullOrEmpty(s)`.

## Ausnahmen

Hierarchie (alle in der BCL):

```
System.Exception
├── NullReferenceException
├── DivideByZeroException
├── IndexOutOfRangeException
├── InvalidCastException
├── InvalidOperationException
├── FormatException
├── OverflowException
├── ArgumentException
├── ArgumentOutOfRangeException
└── System.IO.IOException
```

- Werfen: `throw new MeineAusnahme("Grund");` – eigene Klassen erben `Exception`.
- **Stack Trace am Objekt:** Jede Ausnahme trägt ihre Aufrufkette — die
  Property `StackTrace` liefert sie als Text (`"   bei Typ::Methode in
  datei:zeile"`, je Zeile eine Frame-Zeile):

  ```hx
  try { Riskant(); }
  catch (Exception e)
  {
      Console.WriteLine(e.Message);
      Console.WriteLine(e.StackTrace);    // Ursprungsort der Ausnahme
  }
  ```

  Der Trace wird beim **ersten** Werfen vermerkt; erneutes Werfen
  (`throw e;`) bewahrt den Ursprungsort. Der Fehlerausdruck bei
  *unbehandelten* Ausnahmen zeigt zusätzlich den Weg bis zum Ende.
- Die VM hält zu jeder Methode eine Ausnahmetabelle (try-Bereich, Handler,
  Stapeltiefe, catch-Typ) und sucht beim Werfen den kleinsten umschließenden
  passenden Handler.
- Unbehandelte Ausnahmen enden mit Exit-Code 1 und einem Stack Trace.
- `finally` läuft auf jedem Pfad (auch `return` und `throw`).

## using — Ressourcen automatisch freigeben

`using (Typ name = ausdruck) { ... }` stellt sicher, dass `name.Close()`
am Ende des Blocks aufgerufen wird — **auch bei Ausnahmen, return und
break** (Der Compiler übersetzt es in try/finally):

```hx
using (FileStream datei = File.OpenWrite(Path.Combine("logs", "app.bin")))
{
    BinaryStreamWriter raus = new BinaryStreamWriter(datei);
    raus.WriteString("Daten");
    raus.Close();                        // explizit oder automatisch
}                                        // <- Close() läuft hier garantiert
```

- Jede Klasse mit parameterloser `Close()`-Methode ist using-fähig
  (`Stream`, `FileStream`, eigene Ressourcen-Klassen)
- Verschachtelung und mehrere Ressourcen funktionieren wie in C#

**Zuweisungen als Ausdrücke:** Eine Zuweisung liefert den zugewiesenen
Wert (wie in C#) — dadurch funktionieren Idiome wie
`while ((zeile = leser.ReadLine()) != null)` und Kettenzuweisungen
(`a = b = 0`).

## Wert- und Referenzsemantik

```
System.Object
└── System.ValueType
    ├── int, long, byte, double, char, bool   (Brückenklassen)
    ├── System.Enum  →  eigene enums
    └── eigene structs
```

| | Wertetypen | Referenztypen |
|---|---|---|
| Typen | `int`, `long`, `byte`, `double`, `char`, `bool`, enums, structs | Klassen, Interfaces, Arrays, `string`, Delegates |
| `null` | nein (Compiler prüft) | ja |
| Basis | `System.ValueType` | `System.Object` |
| `is ValueType` | `true` | `false` |

## Basisklassenbibliothek (BCL)

Die BCL ist selbst in HCS geschrieben und liegt in `bcl/`. Wichtige Klassen:

### Kern

| Klasse | Inhalt |
|---|---|
| `System.Object` | `ToString()`, `Equals(other)`, `GetType()` → `System.Type` |
| `System.ValueType`, `System.Enum` | Basen der Wertetypen/enums |
| `System.Type` | Laufzeit-Typinfo (`GetType().Name`) |
| `System.Delegate` | Basisklasse aller Delegates (`GetName`, `GetTarget`) |
| `System.Console` | `WriteLine`, `Write`, `ReadLine`, `WriteError*` |
| `System.Convert` | `ToString(int)`, `ToInt32(string)` |
| `System.Environment` | `Exit(code)` |
| `System.GC` | `Collect()` (Garbage Collection anstoßen) |
| `System.Math` | `Abs` (int/double), `Min`, `Max`, `Sqrt`, `Pow`, `Floor`, `Ceiling`, `Round` |
| `System.Random` | `Next()`, `NextMax(max)`, `NextRange(min, max)`, `NextDouble()` |
| `System.String` | statische Helfer: `IsNullOrEmpty`, `Join(separator, werte)` |
| `System.Text.StringBuilder` | `Append` (string/int/double/bool/char/object), `AppendLine`, `Clear`, `Length`, `ToString` |

### Zahlen-Parsing

`int.Parse`, `long.Parse`, `double.Parse`, `bool.Parse`,
`double.ToString()` – Formatfehler werfen `FormatException`.

### Datum und Zeit

| Klasse | Beschreibung |
|---|---|
| `System.DateTime` | Datum + Uhrzeit (`DateTime.Now()`, `ToString()` → `yyyy-MM-dd HH:mm:ss`, `ToDateString()`, `ToTimeString()`, `Ticks()`) |
| `System.DateOnly` | Nur Datum (`ToString()` → `yyyy-MM-dd`) |
| `System.TimeOnly` | Nur Uhrzeit (`ToString()` → `HH:mm:ss`) |
| `System.TimeSpan` | Zeitspanne: `FromDays/Hours/Minutes/Seconds/Milliseconds`, `Between`, `Total*` (double), Bestandteile (`Days/Hours/...`), `ToString()` → `hh:mm:ss`, Operatoren (`+ - == != < > <= >=`) |
| `System.IO.Path` | `Combine(a, b[, c])` (plattformkorrekt), `GetFileName`, `GetExtension`, `GetDirectoryName` |

Datum und Zeit rechnen:

```hx
DateTime später = DateTime.Now().Plus(TimeSpan.FromHours(3));
TimeSpan dauer = DateTime.Now().Bis(später);
Console.WriteLine(dauer.TotalHours);          // ~3
Console.WriteLine(später > DateTime.Now());   // true
Console.WriteLine(dauer.ToString());          // 03:00:00
```

### Collections

| Klasse | Beschreibung |
|---|---|
| `System.Collections.List<T>` | generische Liste: `Add`, `Count`, Indexer, `Contains`, `RemoveAt`, `Clear`, `GetEnumerator` |
| `System.Collections.Dictionary<K, V>` | Schlüssel-Wert-Map: `Add`, Indexer (liest/schreibt), `ContainsKey`, `Remove`, `Clear`, `Count` |
| `System.Collections.IEnumerable<T>` / `IEnumerator<T>` | foreach-Protokoll (generische Variante — die non-generischen gibt es nicht mehr) |

### System.Linq — Erweiterungen für Sequenzen

`System.Linq.EnumerableExtensions` liefert Erweiterungsmethoden für
jedes `IEnumerable<T>` (z. B. `List<T>`) — `using System.Linq;` genügt:

| Methode | Beschreibung |
|---|---|
| `First()` / `First(predicate)` | erstes (passendes) Element; `InvalidOperationException` bei leerer Sequenz |
| `FirstOrDefault()` / `FirstOrDefault(predicate)` | erstes (passendes) Element oder Typ-Default (0/null) |
| `Last()` | letztes Element |
| `Where(predicate)` | filtert (liefert `List<T>`) |
| `Select<R>(wandler)` | wandelt um (liefert `List<R>`; Typargument explizit angeben) |
| `Count()` / `Count(predicate)` | zählt (alle/passende) Elemente |
| `Any()` / `Any(predicate)` | true, wenn (ein) Element existiert |
| `All(predicate)` | true, wenn alle Elemente erfüllen |
| `Contains(item)` | true, wenn enthalten (Vergleich über `Equals`) |
| `ToList()` / `ToArray()` | kopiert in `List<T>` / `T[]` |
| `OrderBy(keySelector)` | sortiert aufsteigend (stabil); Schlüsseltyp int/long/string/double; liefert `OrderedSequence<T>` |
| `.ThenBy(keySelector)` | ordnet innerhalb gleicher Gruppen weiter (kumulative Ordnung) |
| `Concat(other)` | hängt die andere Sequenz an |
| `Union(other)` | Vereinigung ohne Duplikate (über `Equals`) |
| `Except(other)` | Differenzmenge: Elemente, die in `other` fehlen |
| `Zip<U, R>(other, kombiniere)` | elementweise kombinieren bis eine Sequenz endet; Typargumente explizit |
| `Distinct()` | entfernt Duplikate (Reihenfolge bleibt) |
| `Reverse()` | dreht die Reihenfolge um |
| `Take(n)` / `Skip(n)` | die ersten n / alle außer den ersten n |

Alle Operationen sind **eager** (List-Ergebnisse) — faule Sequenzen
(`yield`) folgen in einer späteren Version. `OrderBy` liefert eine
`OrderedSequence<T>` (implementiert `IEnumerable<T>`, damit Where/Count/…
direkt darauf arbeiten); `ThenBy` ordnet innerhalb der gleich-primär-
Gruppen weiter:

```hx
using System.Linq;

List<int> zahlen = new List<int>();
zahlen.Add(5); zahlen.Add(1); zahlen.Add(9);

Console.WriteLine(zahlen.First(x => x > 2));         // 5
Console.WriteLine(zahlen.Where(x => x > 2).Count()); // 2 — Kette
List<string> texte = zahlen.Select<string>(x => "n" + x);
Console.WriteLine(zahlen.All(x => x > 0));           // true

// Mehrstufig: Name, dann Alter innerhalb gleicher Namen
List<Person> nachName = leute.OrderBy(p => p.Name)
                             .ThenBy(p => p.Alter)
                             .ToList();
List<int> vereinigt = erste.Union(zweite).Except(dritte);
```

### Ein-/Ausgabe

**Dateien und Ordner** (Bequem-Funktionen):

```hx
using System.IO;

string text = File.ReadAllText("eingabe.txt");
string[] zeilen = File.ReadAllLines("eingabe.txt");
File.WriteAllText("ausgabe.txt", "Inhalt");
if (File.Exists("datei.txt")) { File.Delete("datei.txt"); }

Directory.CreateDirectory("ordner");
string[] dateien = Directory.GetFiles("ordner");
string[] ordner = Directory.GetDirectories(".");
if (Directory.Exists("ordner")) { Directory.Delete("ordner"); }
```

**Stream-System** (alle Klassen in `System.IO`):

```
Stream (abstract)                     StreamReader (abstract)    StreamWriter (abstract)
├── MemoryStream                      ├── TextStreamReader       ├── TextStreamWriter
└── FileStream                        └── BinaryStreamReader     └── BinaryStreamWriter
    (Datei-Handle über Intrinsics)
```

```hx
MemoryStream ms = new MemoryStream();
TextStreamWriter raus = new TextStreamWriter(ms);
raus.WriteLine("Hallo ÄÖÜ");            // UTF-8-kodiert (1–3 Bytes je Zeichen)

ms.Position = 0;                         // zurückspulen
TextStreamReader rein = new TextStreamReader(ms);
string zeile = rein.ReadLine();          // "Hallo ÄÖÜ"
string alles = rein.ReadAll();

// Binär: typisierte Werte, little-endian, signiert
BinaryStreamWriter bin = new BinaryStreamWriter(ms);
bin.WriteInt(42);
bin.WriteLong(9000000000L);
bin.WriteString("Grüße");                // int-Längenpräfix + UTF-8-Bytes

ms.Position = 0;
BinaryStreamReader binIn = new BinaryStreamReader(ms);
int x = binIn.ReadInt();
long l = binIn.ReadLong();
string s = binIn.ReadString();
```

| Klasse | Wesentliche Member |
|---|---|
| `Stream` | `Read(buf, off, n)` → Anzahl (0 = Ende), `Write(buf, off, n)`, `Seek(pos)`, `ReadByte()` (−1 = Ende), `WriteByte(w)`, `CanRead/CanWrite/CanSeek/Length/Position`, `Close()` |
| `MemoryStream` | wachsender Bytepuffer im Speicher, `ToArray()`, `SetLength(n)` |
| `StreamReader` | Basis aller Leser: `ReadByte()`, `BasisStream`, `Close()` |
| `TextStreamReader` | `ReadChar()` (int, −1 = Ende), `ReadLine()` (null = Ende; erkennt `\n` und `\r\n`), `ReadAll()` |
| `TextStreamWriter` | `Write(text)`, `WriteChar(c)`, `WriteLine()`, `WriteLine(text)` |
| `BinaryStreamReader` | `ReadByteWert()`, `ReadBool()`, `ReadChar()`, `ReadInt()`, `ReadLong()`, `ReadString()` |
| `BinaryStreamWriter` | `WriteByteWert(w)`, `WriteBool(b)`, `WriteChar(c)`, `WriteInt(i)`, `WriteLong(l)`, `WriteString(s)` |

Binärformat (wie .NETs BinaryWriter): Zahlen little-endian und signiert,
Strings mit `int`-Präfix der UTF-8-Bytelänge (Nicht die Zeichenanzahl!).

### Utilities

```hx
int[] z = { 3, 1, 2 };
Array.Sort(z);  Array.Reverse(z);
int pos = Array.IndexOf(z, 2);
```

### Ausnahmen

Siehe [Ausnahmen](#ausnahmen) – alle Typen stehen in `System` bzw. `System.IO`.

## Reflection

Kompilierte Dateien heißen in Helix **Packages** (in .NET: Assemblys).
Jedes Package (.hxa) trägt die vollständigen Metadaten aller Typen und
Member in sich; Reflection liest sie über `System.Reflection`:

```hx
using System.Reflection;

// Das laufende Package inspizieren:
Package ich = Package.Current();
TypeInfo t = ich.FindType("Demo.Point");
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

// Ein FREMDES Package laden – NUR zum Inspizieren:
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
| `TypeInfo` | `GetFullName`, `GetBaseTypeName`, `GetFlags`, Interfaces, Felder, Methoden (inkl. Parametertypen), Properties, `GetMethods()` etc. als Arrays |
| Alle vier | `GetDocumentation()` (///-Text), `GetAttributeCount()`, `GetAttribute(i)` → `AttributeInfo` |
| `MethodInfo` | `GetName`, `GetReturnTypeName`, `GetParameterCount`, `GetParameterTypeName`, Flags (`IsPublic`, `IsStatic`, `IsVirtual`, `IsAbstract`, `IsOverride`, `IsExtern`, `IsParams`, `IsConstructor`) |
| `AttributeInfo` | `GetName`, `GetValue` (Wert als Text; "" ohne Argument) |
| `FieldInfo` | `GetName`, `GetTypeName`, Flags (`IsPublic`, `IsStatic`, `IsReadOnly`, `IsConst`) |
| `PropertyInfo` | `GetName`, `GetTypeName`, Flags (`IsPublic`, `IsStatic`, `HasGetter`, `HasSetter`) |

Die Flags-Getter lesen Bitmasken (dokumentiert in den BCL-Dateien) —
die Wrapper prüfen Bits mit dem bitweisen Und: `(flags & bit) != 0`.

### Instanzen zur Laufzeit — System.Activator

`Activator.CreateInstance` erzeugt Objekte zur Laufzeit — nach Typnamen
oder generisch; Konstruktor-Argumente werden positional übergeben:

```hx
object objekt = Activator.CreateInstance("Demo.Invoice");
var invoice = Activator.CreateInstance<Invoice>(7, "Coffee");

// Fehlerfälle: unbekannter Typ (InvalidOperationException), kein
// passender Konstruktor (MissingMethodException), Argument passt
// nicht (ArgumentException).
```

Die generische Form bindet der Binder zur Compile-Zeit (der Typname
wird als Literal eingebacken — Generics sind typgelöscht); Typparameter
und Primitive werden mit HX2201 abgelehnt.

### Unit-Tests (`helix test`)

Statische Methoden mit dem `test`-Modifier (oder `test`-Klassen, deren
Methoden alle Tests sind) werden vom Compiler entdeckt — `helix test`
kompiliert im Test-Modus und führt jeden Test einzeln aus (frische VM pro
Test, Fehler stoppen die übrigen nicht, Anzahl der Fehlschläge ist der
Exit-Code). Prüfungen stellt die BCL: `Assert.*`, `AssertCollection.*`,
`Verify.*` und generierte `Mock<T>`-Instanzen.

| Attribut | Wirkung |
|---|---|
| `[Ignore("Grund")]` | Test wird übersprungen (⊘, zählt weder bestanden noch fehlgeschlagen) |
| `[Timeout(ms)]` | bricht einen hängenden Test nach `ms` Millisekunden ab (✗) |
| `[Repeat(n)]` | lässt den Test n-mal hintereinander laufen |
| `[SkipOnOs("os")]` | überspringt den Test zur Laufzeit, wenn das Betriebssystem passt ("windows", "linux", "osx") |

```hx
[Repeat(3)]
test public static void CountsUp()
{
    Counter.count = Counter.count + 1;
}

[SkipOnOs("windows")]
test public static void OnlyOnUnix()
{
    Assert.True(File.Exists("/bin/sh"));
}
```

**Tests-Ordner als Konvention:** Ein Ordner namens `Tests` in einem
Projekt enthält die HCS-Unit-Tests des Projekts und wird vom Build
ausgeschlossen — er läuft ausschließlich per `helix test`. Die BCL testet
sich so selbst: `bcl/Tests/` enthält die Unit-Tests für Collections,
String, StringBuilder, LINQ, yield, JSON, IO, Stopwatch, Environment,
Reflection und Math/Convert:

```bash
helix test bcl/Tests      # die BCL-Unit-Tests (in HCS geschrieben)
```

### Markdown-Doku aus dem Archiv

Die ///-Texte liegen in der .hxa — `helix doc` liest sie (ohne die VM zu
starten) und erzeugt eine Markdown-Datei PRO TYP im Namespaces-Ordner
plus eine `index.md` mit verlinkter Typ-Tabelle (Art + Kurzbeschreibung)
je Namespace:

```bash
helix doc bin/App.hxa               # → docs/ (index.md, Demo/Point.md, …)
helix doc bin/App.hxa --out doku/   # → doku/ …
```

## Bewusst nicht in v1

- Rohe Pointer/`unsafe` (für sichere Puffer-Arithmetik gibt es `Span<T>`)
- Events (kommen später über die BCL: delegate-Felder + add/remove-Muster)
- Constraints für Typparameter (`where T : IComparable`)
- `new T()`, `(T)x`, `is T` in generischen Methoden
- `using`-Blöcke / `IDisposable`
- Threading
- Verschachtelte Klassen, attribute, Teiltypen (`partial`)

Die Weiterentwicklung ist in [PLAN.md](PLAN.md) skizziert.
