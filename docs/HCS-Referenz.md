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
| `int` | 32-Bit-Ganzzahl (Überlauf unchecked) |
| `bool` | `true` / `false` |
| `string` | Unveränderliche Unicode-Zeichenkette |
| `object` | Basistyp aller Werte (Klassen, Arrays, int, bool, string) |
| `void` | Kein Wert (nur als Methodenrückgabetyp) |
| `T[]` | 1-dimensionales Array, z. B. `int[]`, `string[]`, `Tier[]` |

`int`, `bool` und `string` sind implizit zu `object` konvertierbar; Klassen
implizit zu ihrer Basisklasse. Zurück braucht es einen Cast: `(int)obj`,
`(Katze)obj` (bricht mit `InvalidCastException`) oder die Probe `obj is Typ`.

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

## Bewusst nicht in v1

Delegates, Pointer/unsafe, Generics, Interfaces, structs, Enums,
Operator-Overloading, `finally`, `using`-Blöcke, `switch`, `do/while`,
`long`/`double`/`char`, Datei-IO, Threading. Die Roadmap steht in
[PLAN.md](PLAN.md).
