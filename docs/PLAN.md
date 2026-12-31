# Helix – Projektplan

> Diese Datei bündelt Entwurf und Roadmap. Ausführliche Doku:
> [Sprache](HCS-Referenz.md) · [Architektur](ARCHITEKTUR.md) ·
> [CLI](CLI.md) · [Bytecode](BYTECODE.md).

Dieses Dokument hält den gesamten Entwurf des Projekts fest: die Entscheidungen,
die Architektur und die Umsetzungsreihenfolge (Phase 1–8). Es dient als
Lern- und Referenzdokument.

---

## 1. Vision

**Helix** ist eine eigene Laufzeitumgebung (VM) mit eigener Programmiersprache
**HCS (Helix-C#)**. Das Projekt ist bewusst an Java und .NET angelehnt und
dient dem Lernen: Wie funktioniert ein Compiler? Wie funktioniert eine VM?
Wie funktioniert Garbage Collection? Wie debuggt man Bytecode?

Die Sprache HCS orientiert sich an **C# 1.0**. Für die erste Version (v1) ist
der Sprachumfang bewusst klein gehalten – es reicht, wenn ein Programm
vollständig kompiliert und ausgeführt werden kann.

## 2. Zentrale Entscheidungen

| Thema | Entscheidung |
|---|---|
| Umsetzungssprache der Toolchain | C# / .NET (SDK 10, LTS) |
| Name der Sprache | **HCS (Helix-C#)**, Dateiendung `.hx` |
| Sprachumfang v1 | Nur was zum Ausführen eines Programms nötig ist: Klassen, Vererbung, Modifier, Properties, Arrays, Ausnahmen, Kontrollfluss. **Keine** Delegates, keine Pointer, keine Generics, keine Interfaces, keine structs (alles Roadmap) |
| Speicherverwaltung | Einfacher **Mark-and-Sweep**-GC (Stop-the-world, Schwellwert-getriggert) |
| Bytecode | Einfacher **stapelbasierter** Bytecode (~40 Opcodes) |
| Programmformat | ZIP-Archiv `.hxa` (an JAR angelehnt) |
| Archiv-Typen | Anwendung `<name>.hxa` (`type: app`, Entry-Point) und Bibliothek `<name>.lib.hxa` (`type: lib`) |
| Referenzen | Standard: externe Kopie nach `bin/libs/`; Opt-in `--embed` bettet referenzierte Archive ein |
| Auflösungs-Priorität | Externe Bibliothek überschreibt eingebettete Kopie gleichen Namens; danach BCL aus dem SDK-Verzeichnis (wird nie eingebettet) |
| Typkonflikte | Gleicher voller Typname in zwei Archiven = Fehler |
| Dependency-Auflösung v1 | Keine transitiven Abhängigkeiten, kein Versions-Solver – Referenzen sind eine Dateiliste |
| Debugger | REPL: Breakpoints, step/next/finish, backtrace, locals, print, list |
| Build-System | Konvention statt Projektdatei: `src/` als Quellordner, Ausgabename = Ordnername, `libs/` für Referenzen |
| BCL | In HCS selbst geschrieben (`bcl/`), wird zu `libs/core.lib.hxa` neben dem helix-Programm kompiliert; native Funktionen der Runtime werden über `extern`-Methoden (Intrinsics) erreicht |
| Kommentare | Quellcodekommentare auf Deutsch (Lernprojekt) |
| C#-Konvention | Pro C#-Type eine eigene Datei |

## 3. Architektur

```
HelixRuntime/
├── src/
│   ├── Helix.Common/     # Geteilte Grundlagen: Opcodes, .hxa/.hxt-Format, Reader/Writer
│   ├── Helix.Compiler/   # Lexer → Parser (AST) → Binder (Semantik) → Emitter (Bytecode)
│   ├── Helix.Runtime/    # VM: Interpreter, Heap + GC, Typsystem, Intrinsics
│   └── Helix.Cli/        # Das Tool „helix": new, build, run, debug
├── bcl/                  # Basisklassenbibliothek in HCS (System.Object, Console, ...)
├── tests/                # HCS-Testprogramme + eigener Test-Runner (kein NuGet nötig)
├── docs/                 # Dieser Plan, Sprachreferenz, Formatdokumentation
├── publish.sh / .cmd     # Erzeugt publish/<rid> mit helix-Binary + BCL
└── Helix.sln
```

Abhängigkeitsrichtungen: `Cli → Compiler → Common`, `Cli → Runtime → Common`.
Compiler und Runtime teilen sich ausschließlich das Format (Common) – genau wie
bei Java der Compiler (javac) und die JVM nur die .class-Dateien teilen.

## 4. Das Archivformat (.hxa)

Ein `.hxa` ist ein ZIP-Archiv:

```
manifest.json              – Name, Version, Typ (app|lib), Entry-Point
classes/<Typname>.hxt      – pro Klasse eine Binärdatei (Metadaten + Bytecode + Debug-Infos)
src/<Pfad>.hx              – Quelltexte (für Debugger/Anzeige, optional)
libs/<name>.lib.hxa        – eingebettete Bibliotheken (nur bei --embed)
```

Eine `.hxt`-Typdatei enthält: Typname, Flags, Basistyp, Felder, Methoden
(Signatur, Flags, lokale Variablen, Bytecode, Ausnahmetabellen, Zeilentabelle,
lokale Variablennamen), Properties sowie String-/Methoden-/Feld-Referenztabellen.

**Debug-Infos liegen direkt in der Typdatei** (statt separater `debug/`-Einträge),
damit eine Klasse mit einem einzigen Lesevorgang komplett geladen ist.

## 5. Der Bytecode (Überblick)

Stapelbasiert, Operanten sind absolute Offsets. Wichtige Gruppen:

- **Konstanten/Lokale:** `LdcI4`, `LdcStr`, `LdcNull`, `LdLoc`, `StLoc`, `LdArg`, `StArg`
- **Arithmetik/Vergleich:** `Add` (auch String-Verkettung), `Sub`, `Mul`, `Div`, `Mod`, `Neg`, `Eq`, `Ne`, `Lt`, `Gt`, `Le`, `Ge`
- **Steuerfluss:** `Br`, `BrTrue`, `BrFalse`, `Ret`
- **Objekte:** `NewObj`, `LdFld`, `StFld`, `LdSFld`, `StSFld`, `CastClass`, `IsInst`
- **Arrays:** `NewArr`, `LdElem`, `StElem`, `LdLen`
- **Aufrufe:** `Call` (statisch), `CallVirt` (virtuell), `CallIntr` (Intrinsics)
- **Ausnahmen:** `Throw` + Ausnahmetabelle pro Methode (try-Bereich → Handler)

Virtueller Dispatch läuft über Namen + Parametertypen von der tatsächlichen
Laufzeitklasse aufwärts. Überschatten ohne `override` ist verboten, daher ist
das eindeutig.

## 6. Garbage Collection

- Der Heap verwaltet `HelixObject`- und `HelixArray`-Instanzen in einer Liste.
- Strings sind unveränderlich und werden von der .NET-GC verwaltet (bewusste
  Vereinfachung – ein Lernkommentar im Code erklärt das).
- Triggern: Schwellwert an Allokationen oder `System.GC.Collect()`.
- Mark-Phase: iterative Markierung von den Roots (alle Frames: Operandenstapel
  + Locals, statische Felder, Temp-Roots der VM).
- Sweep-Phase: nicht markierte Objekte aus der Liste entfernen.

## 7. Die CLI (`helix`)

| Befehl | Bedeutung |
|---|---|
| `helix new <name>` | Projektskelett mit `src/Main.hx` (`--lib` für Bibliotheken) |
| `helix build [pfad]` | Kompiliert `src/**/*.hx` (oder `*.hx` direkt) → `bin/<name>.hxa`; `--lib` → `.lib.hxa`; `--embed`; `--ref <datei>`; `--bcl <datei>` |
| `helix run <app.hxa> [-- args]` | Baut das Archiv-Set (App + libs + BCL) und führt aus; Rückgabewert von `Main` wird Exit-Code |
| `helix debug <app.hxa>` | Interaktiver REPL-Debugger |
| `helix help` / `helix version` | Hilfe / Version |

Referenzen beim Build: `--ref`-Angaben + `libs/*.lib.hxa` im Projekt +
implizit die BCL. Nach dem Build werden referenzierte Bibliotheken (außer der
BCL) nach `bin/libs/` kopiert.

## 8. Die Basisklassenbibliothek (v1)

In HCS geschrieben: `System.Object`, `System.Console`, `System.Math`,
`System.GC`, `System.Exception` (+ abgeleitete Standardausnahmen),
`System.Type`, `System.Convert`, `System.Environment`,
`System.Collections.ArrayList` sowie die Brückenklassen `System.String` und
`System.Int32`, über die die Primitives ihre Member bekommen.

**Intrinsics so klein wie möglich:** Nur rohe VM-Fähigkeiten sind der Runtime
vorbehalten – Konsole (WriteLine/Write/ReadLine), `GC.Collect`,
`Environment.Exit`, `Object.GetType` (Typinformation), die rohen
String-Operationen (Length, Substring, ToUpper, … – ohne char-Typ kann HCS
Zeichen nicht direkt lesen) und `Int32.ToString` (int → string).
Alles Weitere steht in HCS: `int.Parse` (zeichenweise über Substring),
`Math.Abs/Min/Max`, `Convert.*`, `String.IsNullOrEmpty`, `Object.ToString`
(über `GetType().Name`) und `Object.Equals` (über `==`).

## 9. Umsetzungsreihenfolge (Phase 1–8) – Status: umgesetzt ✅

1. ✅ **Solution-Skelett + CLI-Grundgerüst** – Projekte, Befehls-Dispatch, Hilfe.
2. ✅ **Format + Reader/Writer (`Helix.Common`)** – manifest.json, .hxt-Binärformat, ZIP-Archiv.
3. ✅ **Lexer + Parser** – Token, AST, Diagnosen mit Datei/Zeile.
4. ✅ **Binder + Emitter + Runtime-Kern** – Semantik, Bytecode, VM, erster `helix run` („Hallo Welt").
5. ✅ **Mark-and-Sweep-GC** – Heap, Roots, Trigger, `GC.Collect()`.
6. ✅ **Sprachausbau (im reduzierten Umfang)** – Modifier (public/private/internal/protected, static, virtual, override, abstract, sealed, readonly, const, extern), Properties (auch Auto-Properties und Indexer), Arrays, `is`/Casts, String-Operationen, statische Konstruktoren.
7. ✅ **Ausnahmen + Debug-Infos + REPL-Debugger** – try/catch, Laufzeitfehler als HCS-Ausnahmen, Breakpoints/Step/Locals/Print/List/Backtrace.
8. ✅ **BCL + Publish + Tests** – bcl/ in HCS, publish.sh/.cmd → `publish/<rid>/`, eigener Test-Runner (22 Tests, alle bestanden) mit End-to-End-Programmen.

Ergänzt während der Umsetzung: der Befehl `helix dump` (Archiv-Inspektor
mit Bytecode-Disassembler) – zeigt das Format offen und hilft beim Lernen
und Fehlersuchen.

## 9a. Qualitätsschnitt für v1.0 (umgesetzt ✅)

- **Formatversions-Prüfung** beim Öffnen von Archiven (zu neu/zu alt → klare Meldung).
- **„Nicht alle Codepfade geben einen Wert zurück"** (HX2128): Rückgabe-, throw-,
  if-, endlose-Schleifen- und try-Analyse im Binder.
- **UTF-8-Konsolen-Encoding** in der CLI (Umlaute unter Windows).
- **GC-Rooting für den Debugger-Evaluator** (`PushTempRoot`/`PopTempRootsTo`) –
  Werte können während der Auswertung nicht mehr eingesammelt werden.
- **Get-only Auto-Properties**: Backing-Field ist `readonly`, Zuweisung nur im
  Konstruktor der eigenen Klasse (wie in C#), sonst Fehler „schreibgeschützt".
- **Automatisierte Debugger-Tests** (3 skriptgesteuerte Szenarien über injiziertes
  Ein-/Ausgabe – REPL ohne Konsole testbar).

## 10. Status der Sprachfeatures (nach B1–B6)

Umgesetzt in Phase B (alle mit End-to-End-Tests):

- ✅ `finally` (auf allen Pfaden: normal, return, throw, break, Rethrow)
- ✅ `double` (Gleitkomma mit LdcR8, Math.Sqrt/Pow/Floor/Ceiling/Round)
- ✅ `char` (Zeichenliterale, String-Indexer `s[i]`, char-Arithmetik)
- ✅ `do/while`, `switch` (int/char/double/string/enum, kein Fallthrough)
- ✅ `enum` (benannte int-Konstanten, casts, switch-Unterstützung)
- ✅ Operator-Überladung (`op_Addition` etc., statisch, wie in C#)
- ✅ `params`-Arrays und optionale Parameter (mit Literal-Defaults, cross-Archiv)
- ✅ Compound-Zuweisung auf Array-Elemente und Indexer (`liste[0] += x`, Dup2-Opcode)
- ✅ Interfaces (Vererbung, Implementierungsprüfung, virtuelle Aufrufe, `is`)
- ✅ `foreach` (über Arrays und IEnumerable)
- ✅ **Generics (reifiziert)**: `List<T>`, `Dictionary<K, V>` – Typparameter-Substitution
  zur Compilezeit (Copies mit substituierten Signaturen, geteilte Bodies) und
  zur Laufzeit (String-Substitution in den Typ-Refs der .hxt-Definition)
- ✅ **Generische Interfaces**: `IEnumerable<T>` / `IEnumerator<T>` in der BCL,
  `List<T>` implementiert sie; Zuweisung (`IEnumerable<int> x = liste`), virtueller
  Aufruf über das Interface, als Parametertyp, und `foreach` nutzen sie automatisch

## 10b. Intrinsics-Migration (18 HCS-Übernahmen ✅)

18 Operationen wurden von VM-Intrinsics zu reinen HCS-Implementierungen
migriert — die BCL zeigt jetzt, wie String-Verarbeitung tatsächlich
funktioniert (über char-Indexer und Konkatenation):

| BCL-Methode | HCS-Implementierung |
|---|---|
| `String.ToUpper/ToLower` | char-Loop mit ASCII-Bereichsprüfung + Konkatenation |
| `String.Contains` | `IndexOf(v) >= 0` |
| `String.IndexOf` | Naive char-Such-Loop O(n·m) |
| `String.Replace` | Inline-Such-Loop + Konkatenation |
| `String.Trim` | Grenz-Suche + Substring |
| `String.StartsWith/EndsWith` | char-Vergleichs-Loop |
| `String.Split` | 2-Pass: Teile zählen + Substring-Array |
| `String.CompareTo` | char-Vergleichs-Loop |
| `Char.IsDigit/IsLetter/IsWhiteSpace` | ASCII-Bereichsprüfung |
| `Math.Abs(double)` | `value < 0 ? -value : value` |
| `Math.Floor/Ceiling/Round` | Cast-basiert bzw. `-Floor(-v)` / `Floor(v + 0.5)` |
| `Int32.ToString` | div/mod-Loop mit char-Arithmetik |

**Verbleibende 29 VM-Intrinsics** (alle irreduzibel):

| Kategorie | Intrinsics |
|---|---|
| Konsole (5) | WriteLine, Write, ReadLine, WriteError, WriteErrorLine |
| String-Roh (3) | get_Length, get_Item (char-Zugriff), Substring |
| Typ (1) | Object.GetType |
| Mathe (2) | Sqrt, Pow (IEEE-Gleitkomma) |
| Zahlen (2) | Double.ToString, Double.Parse |
| System (2) | GC.Collect, Environment.Exit |
| IO (10) | File.ReadAllText/WriteAllText/ReadAllLines/Exists/Delete, Directory.* (5) |
| Zufall (4) | Next, NextMax, NextRange, NextDouble |

## 10c-3. `struct` — immutable Wertetypen (✅)

`struct` definiert unveränderliche Wertetypen (immutable by default):
- Zuweisung teilt die Referenz (sicher, da unveränderlich)
- `null` nicht möglich (IsValueType ✓)
- Implizit `sealed` (keine Vererbung)
- Nur `get`-Properties (set → Compile-Fehler)
- Felder implizit `readonly`
- Basisklasse: `System.ValueType`
- Wert-Gleichheit über Operator-Überladung (`==`/`!=`)

Die BCL enthält `System.ValueType` (Basis aller Wertetypen) und
`System.Enum` (Basis aller enums, erbt von ValueType). Die Hierarchie:
```
Object
└── ValueType
    ├── Int32, Double, Boolean, Char (Brückenklassen)
    ├── Enum → (user enums wie Farbe)
    └── (user structs wie Punkt)
```

Bewusst: **keine Copy-on-Assignment** — immutable Objekte können sicher
geteilt werden (wie .NET-Strings). Copy-Semantik wäre nur bei mutable
structs nötig (v2 mit Stack-Allokation).

## 10c-2. Wertetypen vs. Referenztypen + Array-Utility (✅)

**Typsystem-Unterscheidung:**
- `TypeSymbol.IsValueType` / `RuntimeType.IsValueType` — Wertetypen
  (int, double, char, bool, enum) werden bei Zuweisung KOPIERT und
  können nicht null sein. Referenztypen (string, Klassen, Arrays,
  Interfaces) teilen die Referenz.
- Binder: `null`-Zuweisung an Wertetypen → Compile-Fehler

**Neue BCL-Klassen:**
- `System.Boolean` — Brückenklasse mit HCS `ToString()` und extern `Parse()`
- `System.Array` — statische Utility-Klasse: `Sort` (int/string/double),
  `IndexOf` (int/string/double), `Reverse` (int/string/double)

## 10c. BCL-Erweiterungen (Phase C – alle umgesetzt ✅)

- ✅ `StringBuilder` (Append/AppendLine/Clear/ToString für string/int/double/bool/char/object)
- ✅ **Datei-IO**: `System.IO.File` (ReadAllText/WriteAllText/ReadAllLines/Exists/Delete) und
  `System.IO.Directory` (Exists/CreateDirectory/GetFiles/GetDirectories/Delete) — Intrinsics mit IOException-Behandlung
- ✅ `Console.Error` (`WriteError`/`WriteErrorLine` → stderr)
- ✅ `Random` (`Next`, `NextMax`, `NextRange`, `NextDouble` — Intrinsic)
- ✅ `String.Join` (reine HCS-Implementierung), `String.CompareTo` (Intrinsic, ordinal)
- ✅ `System.IO.IOException`, `System.ArgumentException` (neue Ausnahmeklassen)

## 10d. Phase D: Tooling + neue Primitive (✅)

**Tooling:**
- ✅ D1: Transitive Referenzen (Dependencies im Manifest, rekursives Laden)
- ✅ D2: Fehlermeldungen mit Quellauszug + Caret-Zeile
- ✅ D3: publish.cmd Review (Windows-Seite, Syntax verifiziert)
- ✅ D4: `helix test` Befehl (kompiliert src/ + tests/, führt aus)

**Neue Primitive:**
- ✅ `long` (64-Bit-Ganzzahl: LdcI8-Opcode, long-Arithmetik, Int64-Brücke)
- ✅ `float` (Alias für double in v1 — 64-Bit statt 32-Bit, dokumentiert)
- ✅ `byte` (8-Bit Unsigned, .NET byte, promoted zu int in Arithmetik)
- ✅ `DateTime` / `TimeOnly` / `DateOnly` (structs mit long-Feld, Intrinsics
  für Now + Format)

**Conversion-Matrix:**
```
byte → int → long → double
char → int → long → double
float = double (Alias)
int → byte  (implizit, ohne Bereichsprüfung in v1)
long → int  (explizit, Cast)
```

## 10e. Phase E: Sprach-Features (✅)

**String-Interpolation** (`$"Hallo {name}!"`):
- Lexer liest `$"..."` in Parts (Text + Ausdrucks-Löcher)
- Parser desugart zu Verkettung (`"Hallo " + name + ...`) — keine VM-Änderung
- `{{ }}` = literale Klammern, `\n` etc. wie in normalen Strings

**Generische Methoden** (`T Max<T>(T a, T b)`):
- Typparameter in Methodendeklaration + explizite Typargumente am Aufruf
  (`Max<int>(1, 2)`) mit Backtracking-Lookahead (abgrenzen von `<`-Vergleich)
- Typ-Inferenz aus den Argumenten; widersprüchliche/fehlende Ableitung → Fehler
- Rumpf wird EINMAL kompiliert — die VM ist dynamisch getypt; Typparameter
  werden in Signaturen als "object" serialisiert
- Auf T-Werten: arithmetische/vergleichende Operatoren (dynamisch) und
  `System.Object`-Member (ToString/Equals/GetType — Dispatch über Brückenklasse
  bei Primitives). Nicht erlaubt: `new T()`, `(T)x`, `is T`
- FormatVersion 3 (MethodDefinition.TypeParameters)

**Delegates** (ohne Events — die kommen später über die BCL):
- `delegate int Rechner(int a, int b);` — abgebildet als Typ mit
  TypeFlags.Delegate + Signatur-Methode `.invoke` (wiederverwendet die
  komplette Typ-Serialisierung; externe Archive lesen die Signatur)
- Methodengruppen-Konvertierung (`Rechner r = Werkzeuge.Addiere;`) mit
  Signaturprüfung (Parameter kontravariant, Rückgabe kovariant, wie in C#)
- Delegates als Parameter (Callbacks), Felder, Locals, Array-Elemente
- Instanzmethoden: Empfänger wird im Delegaten festgehalten (Closure über this)
- VM: `HelixDelegate`-Objekt (Target + Method), Opcodes `NewDelegate` (47),
  `CallDelegate` (48); GC verfolgt das Target
- Primitive Empfänger dispatchen über ihre Brückenklasse
  (`42.ToString()` → `System.Int32::ToString`)

**BCL-Delegates** (wie in .NET): `Action`, `Action<T>`, `Action<T1, T2>`,
`Func<TResult>`, `Func<T, TResult>`, `Func<T1, T2, TResult>` — generische
Delegates funktionieren end-to-end (Deklaration, Instanziierung
`Action<string>`, Signaturprüfung, `is`-Probe). Dazu: generische Delegates
im Parser/Binder (Typparameter in delegate-Deklarationen) und die
Duplikatprüfung akzeptiert `Action` + `Action<T>` nebeneinander.

## 10f. Phase F: Reflection (✅)

**Packages (= Assemblys in .NET):** Jede .hxa-Datei trägt ihre vollständigen
Metadaten bereits in sich (die .hxt-Typdefinitionen: Name, Flags, Basis,
Felder, Methoden mit Parametertypen, Properties, Interfaces) – Reflection
liest genau diese Daten.

**BCL-API (System.Reflection):** `Package`, `TypeInfo`, `MethodInfo`,
`FieldInfo`, `PropertyInfo` – HCS-Wrapper mit Gettern für alle Metadaten
plus Bequem-Wrapper (IsPublic, IsStruct, HasGetter, …, GetMethods() als
Arrays). Konvention wie bei System.Type: Feld 0 der Wrapper-Instanz trägt
das Handle (bzw. Feld 0/1 bei Member-Wrappern).

**VM-Seite:** ~40 Intrinsics als dünne Leser der Archiv-Metadaten
(Package::LoadPackage/Current/Get*, TypeInfo::Get*, MethodInfo::Get*, …).
Handles sind Indizes in zwei VM-Registrierungen (_reflectionPackages,
_reflectionTypes).

**LoadPackage ohne Kontext-Effect:** Geladene Packages landen NICHT im
Archiv-Set der VM – sie sind nur lesbar. Man kann fremde Packages
inspizieren (z. B. die BCL), ohne Typkonflikte zu riskieren oder die
Ausführung zu beeinflussen.

**Bugfix dabei:** Struct-Flags fehlten im Archiv (type.Flags wurde im
Binder nicht aktualisiert) – Reflection zeigte IsStruct=false. Jetzt
korrekt; IsValueType wurde bisher nur über die ValueType-Basisklasse
abgeleitet.

**System.Delegate als Basisklasse:** Alle delegate-Deklarationen erben
implizit von der BCL-Klasse `System.Delegate` (wie in .NET). Member:
`GetName()` (Methodenname), `GetTarget()` (Empfänger, null bei statisch),
`ToString()` ("delegate: Name"). Die VM liefert die Informationen aus dem
`HelixDelegate`-Objekt über drei Intrinsics; Member-Lookup auf Delegat-
Werten läuft über die normale Basisklassen-Kette.

**Serialisierungskorrektur:** Typparameter werden wieder unter ihrem Namen
("T") serialisiert statt als "object" — ResolveRuntimeGeneric kann sie
substituieren, externe generische Instanzen behalten ihre Typen
(`List<int>.Add(int)` statt `Add(object)`). Instanzierte generische
Methoden verweisen über `MethodSymbol.GenericDefinition` auf ihre
Definition, damit Methoden-Refs zur Archiv-Definition passen.

**Bugfix:** Klassen-Arrays mit einfachen Namen in Namespaces
(`Ding[] x = ...` in `namespace Arr`) wurden nicht aufgelöst — jetzt
resolviert ResolveWrittenName den Elementtyp im Namespace-Kontext.

Bewusst weiter zurückgestellt:
- Events (über die BCL: Delegate-Felder + add/remove-Muster)
- Pointer/unsafe
- Constraints für Typparameter (`where T : IComparable`)
- `new T()`, `(T)x`, `is T` in generischen Methoden
- `using`-Blöcke (Protokoll-Ansatz definiert, Implementierung offen)
- Threading
