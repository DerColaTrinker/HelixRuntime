# Helix – Architektur

Dieses Dokument beschreibt den Aufbau des Helix-Systems: die
Compiler-Pipeline, das Archivformat, die virtuelle Maschine und die
Design-Entscheidungen. Die Sprachsyntax steht in
[HCS-Referenz.md](HCS-Referenz.md), die Werkzeuge in [CLI.md](CLI.md).

---

## Inhaltsverzeichnis

1. [Gesamtbild](#gesamtbild)
2. [Projektstruktur](#projektstruktur)
3. [Compiler-Pipeline](#compiler-pipeline)
4. [Archivformat (.hxa / .hxt)](#archivformat-hxa--hxt)
5. [Virtuelle Maschine](#virtuelle-maschine)
6. [Intrinsics](#intrinsics)
7. [Basisklassenbibliothek und Bootstrapping](#basisklassenbibliothek-und-bootstrapping)
8. [Generics — reifiziert](#generics--reifiziert)
9. [Delegates](#delegates)
10. [Reflection](#reflection)
11. [Semantische Entscheidungen](#semantische-entscheidungen)
12. [Bewusste Vereinfachungen](#bewusste-vereinfachungen)

---

## Gesamtbild

```
┌────────────────────────────────────────────────────────────────┐
│  CLI (helix)  new · build · run · debug · dump · test          │
├────────────────────────────────────────────────────────────────┤
│  Compiler                       Runtime                        │
│  ┌──────────┐                   ┌──────────────────────────┐   │
│  │ Lexer    │  Tokens           │  VM: Interpreter         │   │
│  │ Parser   │→ Syntaxbaum       │  ├ Frames + Stapel       │   │
│  │ Binder   │→ Symbole/Diagn.   │  ├ Heap + Mark/Sweep-GC  │   │
│  │ Emitter  │→ Bytecode         │  ├ Ausnahmetabellen      │   │
│  └──────────┘                   │  ├ Debugger-Schnittstelle│   │
│        │                        │  └ Intrinsics (83)       │   │
│        ▼                        └──────────▲───────────────┘   │
│  .hxa-Archiv (ZIP) ─────────────────────────┘                  │
│  Manifest · Typdefinitionen · Quellen · eingebettete Libs       │
├────────────────────────────────────────────────────────────────┤
│  BCL: Basisklassenbibliothek — komplett in HCS geschrieben     │
│  (Object, Console, Math, Collections, IO, Reflection, …)       │
└────────────────────────────────────────────────────────────────┘
```

Das Leitprinzip: **Die VM enthält nur irreduzible Fähigkeiten
(Intrinsics). Alles, was sich in HCS ausdrücken lässt, lebt in der BCL** –
so wie die Java-Klassenbibliothek auf der JVM aufbaut.

## Projektstruktur

| Pfad | Inhalt |
|---|---|
| `src/Helix.Common` | Geteilte Formate: Opcodes, `.hxa`/`.hxt`-Reader/Writer, Manifest, Flags |
| `src/Helix.Compiler` | Lexer, Parser, Binder (semantische Analyse), Emitter |
| `src/Helix.Runtime` | VM: Interpreter, Heap/GC, Typsystem, Intrinsics, Debugger-Kern |
| `src/Helix.Cli` | Das Tool `helix` (alle Unterbefehle) |
| `bcl/` | BCL-Quellcode in HCS (`System/*.hx`) |
| `tests/System.UnitTests` | Testsuite: Compiler-Unit-Tests, End-to-End und Debugger (46 Stück, eigener Runner ohne NuGet) |
| `publish.sh` / `publish.cmd` | Baut Single-File-Binary + BCL nach `publish/<rid>/` |
| `docs/` | Diese Dokumentation |

Alle Kommentare im Quellcode sind auf Deutsch (Lernprojekt).

## Compiler-Pipeline

### 1) Lexer (`HelixLexer`)

Erzeugt Tokens mit Position (Datei, Zeile, Spalte). Behandelt:
Schlüsselwörter (inkl. `struct`, `delegate`, `long`-Suffix `123L`),
Zahlen- und Zeichenliterale mit Escapes, Strings und **interpolierte
Strings** (`$"..."` wird in eine Parts-Liste zerlegt: Textbausteine +
Ausdrucks-Löcher).

### 2) Parser (`HelixParser`)

Baut den Syntaxbaum (Deklarationen → Anweisungen → Ausdrücke). Besonderheiten:

- **Backtracking-Lookahead** für `Max<int>(1, 2)`: `<` ist entweder
  Vergleich oder Typargumentliste – der Parser prüft per Lookahead
  (`< Typ > (`) und verwirft im Zweifel Diagnosen des Versuchs.
- **Desugaring im Parser:** `$"a {x} b"` wird zu `("a" + x + " b")`
  aufgebaut – Binder und VM brauchen keine Interpolation zu kennen.
- delegate-Deklarationen werden als Klassen mit einer einzigen
  Signatur-Methode `.invoke` abgebildet (siehe [Delegates](#delegates)).

### 3) Binder (`HelixBinder` + `ExpressionBinder`)

Semantische Analyse: Typen deklarieren, Member auflösen, Ausdrücke
typisieren, Regeln prüfen (der Binder annotiert den AST direkt mit
`BoundType`/`BoundSymbol` – es gibt keinen separaten "Bound Tree").

- **Namensauflösung:** Namespaces, `using`s, interne und externe Typen
  (aus referenzierten Packages), generische Instanzen (`List<int>`),
  Typparameter (Klassen- und Methoden-Ebene).
- **Überladungsauflösung:** Kostenmodell (`ConversionCost`) – exakt 0,
  implizite Umwandlung 1, unmöglich −1; `params` und optionale Parameter
  berücksichtigt.
- **Brückenklassen:** Primitives haben ihre Member in BCL-Klassen
  (`int` → `System.Int32`). Innerhalb von Brückenklassen mappt `BindThis`
  `this` auf das primitive Empfangsobjekt.
- **Desugaring im Binder:** `foreach` über Arrays → Indexschleife,
  über `IEnumerable` → `GetEnumerator()`/`MoveNext()`/`Current`;
  `finally` → Duplizierung der Rumpf-Blöcke in allen Abgangspfaden.
- **Fehlermeldungen** mit Code (`HX****`), Position, Quellauszug und
  Caret-Zeile (siehe [CLI.md](CLI.md)).

### 4) Emitter (`HelixEmitter`)

Übersetzt den gebundenen AST in Bytecode: Konstanten in Tabellen,
Variablen in Slots, Sprunglabels in Offsets, berechnet `MaxStack` und
Lokalanzahl je Methode, erzeugt Ausnahme- und Zeilentabellen (für den
Debugger) und schreibt das `.hxa`-Archiv.

## Archivformat (.hxa / .hxt)

Ein **Package** (`.hxa`) ist ein ZIP-Archiv:

| Eintrag | Inhalt |
|---|---|
| `manifest.json` | Name, Version, Art (`app`/`library`), Formatversion, Abhängigkeiten (Name + Version) |
| `classes/<FullName>.hxt` | **Eine Typdatei pro Klasse** – der voll qualifizierte Name ist der Dateiname |
| `src/*.hx` | Quelltexte (optional, für Debugger und Anzeige; `--no-src` unterdrückt) |
| `libs/<name>.lib.hxa` | eingebettete Bibliotheken (opt-in über `--embed`) |

Eine `.hxt`-Datei enthält die **vollständige Typdefinition** – sie ist die
Grundlage von Reflection und der Laufzeit:

- Name, Flags (public/abstract/…/struct/delegate), Basistyp-Verweis,
  Interface-Verweise, **///-Dokumentation**, **Attribute**
- Felder: Name, Typverweis, Flags, Konstante (bei `const`), Doku, Attribute
- Methoden: Name (Konstruktoren `.ctor`/`.cctor`), Rückgabetyp,
  Parametertypen, Flags, Typparameter, Doku, Attribute, Default-Werte
  optionaler Parameter, **Bytecode**, Ausnahmetabelle, Zeilentabelle
  (Debugger), lokale Namen
- Properties: Name, Typ, Getter/Setter-Namen, Doku, Attribute
- Tabellen: Typverweise, Strings, Methoden-Referenzen, Feld-Referenzen
  (dedupliziert; Opcodes verweisen per Index)

`FormatVersion` (aktuell **4**) wird beim Laden geprüft – alte Archive
bekommen eine klare Meldung, neu zu bauen.

**Arten von Packages:**

| | `.hxa` (App) | `.lib.hxa` (Bibliothek) |
|---|---|---|
| Einstiegspunkt | `Main` nötig | keiner |
| Abhängigkeiten | lädt `bin/libs/*.lib.hxa` + eingebettete | kann selbst referenzieren |
| BCL | immer aus dem SDK-Verzeichnis (nie eingebettet) | dito |

**Referenz-Auflösung zur Laufzeit** (Reihenfolge):

1. Eingebettete Bibliotheken (`--embed`)
2. Externe unter `bin/libs/` – eine externe Kopie überschreibt eine
   eingebettete gleichen Namens (Hotfix-Verhalten)
3. **Transitiv**: die im Manifest vermerkten Abhängigkeiten werden
   rekursiv (BFS) nachgeladen
4. Die BCL (`core`) immer zuletzt aus dem SDK-Verzeichnis

## Virtuelle Maschine

### Ausführungsmodell

Stapelbasiert. Jede Instruktion: 1 Opcode-Byte + Operanden (Größen
stehen in `HelixOpCodeInfo`). Ein `Frame` hält: Methode, Programmzähler,
Auswertungsstapel, lokale Slots (this + Parameter + Locals). Die VM
begrenzt die Aufruftiefe (2000 Frames → `StackOverflow`-Meldung statt
.NET-Absturz).

Alle Werte zur Laufzeit sind `object?` (boxed): `int`, `long`, `double`,
`char`, `byte`, `bool`, `string`, Arrays, Instanzen, Delegates, `null`.
Deshalb sind generische Rümpfe **einmal** kompiliert ausführbar.

**Breitenkonvertierung bei Zuweisung:** Da die VM dynamisch speichert,
emittiert der Emitter bei Zuweisungen an `long`/`double`-Ziele einen
`CastClass`, wenn der Wert enger typisiert ist (int → long, int/long →
double) – bei Feldern, lokalen Variablen, Parametern und Aufrufargumenten.
Sonst würde `long x = 0; x << 40` mit int-Maske (31 statt 63) rechnen und
`double d = 5; d / 2` ganzzahlig dividieren.

### Opcode-Kategorien (55 Opcodes)

| Gruppe | Opcodes |
|---|---|
| Stapel | `Nop`, `Pop`, `Dup`, `Dup2` |
| Konstanten | `LdcI4`, `LdcI8`, `LdcR8`, `LdcChar`, `LdcStr`, `LdcNull`, `LdcTrue`, `LdcFalse` |
| Lokale/Argumente | `LdLoc`, `StLoc`, `LdArg`, `StArg` |
| Arithmetik/Vergleich | `Add` (auch String-Verkettung), `Sub`, `Mul`, `Div`, `Mod`, `Neg`, `Eq`, `Ne`, `Lt`, `Gt`, `Le`, `Ge` |
| Bitweise | `And`, `Or`, `Xor`, `Not`, `Shl`, `Shr` (signenerhaltend) |
| Sprünge | `Br`, `BrTrue`, `BrFalse` (absolute Ziele) |
| Felder | `LdFld`, `StFld`, `LdSFld`, `StSFld` |
| Arrays | `NewArr`, `LdElem`, `StElem`, `LdLen` |
| Aufrufe | `NewObj`, `Call`, `CallVirt`, `CallIntr`, `NewDelegate`, `CallDelegate` |
| Steuerung | `Ret`, `Throw` |
| Typen | `CastClass`, `IsInst` |

### Methoden-Dispatch ohne vtable

`CallVirt` notiert die **deklarierte** Methode (Typ + Name + Parametertypen).
Die VM sucht die Implementierung **ab der tatsächlichen Laufzeitklasse des
Empfängers** aufwärts durch die Vererbungskette (Name + Signatur sind in
der Kette eindeutig, weil Überschatten ohne `override` verboten ist).
Primitives und Delegates haben keine Laufzeitklasse – sie dispatchen über
ihre **Brückenklasse** (`42.ToString()` → `System.Int32::ToString`).

### Ausnahmen

Jede Methode trägt eine Tabelle `(tryStart, tryEnd, handlerStart,
Stapeltiefe, catchTyp)`. Beim Werfen sucht die VM im aktuellen Frame den
kleinsten umschließenden try-Bereich mit passendem catch-Typ, bereinigt
den Stapel auf die gespeicherte Tiefe, legt die Ausnahme oben ab und
springt zum Handler. Passt nichts, poppt der Frame – der Vorgänger ist
dran. Ohne Handler: Exit-Code 1 + Stack Trace.

**Stack Trace am Ausnahme-Objekt:** Beim Werfen erfasst die VM die
Aufrufkette (alle Frames, innerste zuerst, mit Datei+Zeile aus der
Zeilentabelle) und schreibt sie beim **ersten** Wurf in das Feld
`stackTrace` von `System.Exception` – lesbar über die Property
`Exception.StackTrace`. Erneutes Werfen bewahrt den Ursprungsort
(.NET: `throw;`-Semantik, auch für `throw e;`).

### Garbage Collection

Mark-and-Sweep, stop-the-world:

- **Roots**: alle lokalen Slots aller Frames, statische Felder
- **Mark**: iterativ (Worklist, kein Rekursionslimit); Instanzen verfolgen
  ihre Felder, Arrays ihre Elemente, Delegates ihr Target
- **Sweep**: nicht markierte Objekte werden entfernt, Mark-Bits zurückgesetzt
- **Trigger**: Schwellwert auf der Heap-Objektanzahl; manuell über `GC.Collect()`
- **Debugger-Integration**: der Debugger rootet zusätzlich die sichtbaren
  Frames, damit `print`/`locals` keine toten Objekte melden

### Debugger-Unterstützung

- **Zeilentabelle** je Methode (Instruktions-Offset → Quellzeile) + lokale
  Namen → Quelltextanzeige, Breakpoints, `locals`, Ausdrucksauswertung
- **StopMode**: None / StepIn / StepOver / StepOut – der Interpreter prüft
  nach jeder Instruktion `CheckStop`
- Breakpoints per Methode+Offset oder Datei+Zeile
- Der Debug-REPL (siehe [CLI.md](CLI.md)) steuert den Controller an

### Laufzeit-Typsystem

`RuntimeType`-Objekte spiegeln die `.hxt`-Definitionen: Felder mit Slots,
Methoden mit Namen+Signatur, Flags, Basiskette, Interfaces. Generische
Definitionen (`List<T>`) werden im Cache unter ihrem Basisnamen geführt;
`ArchiveSet.ResolveRuntimeGeneric` instanziiert sie bei Bedarf durch
**String-Substitution in den Typverweisen** ("T" → "int") – die Indizes
aller Referenztabellen bleiben gültig.

## Intrinsics

Intrinsics sind die **irreduziblen** Fähigkeiten: alles, was ohne
Betriebssystem/Hardware-Zugriff nicht in HCS schreibbar ist. Sie sind an
`Typ::Methode`-Namen gebunden und werden von `extern`-Methoden der BCL
aufgerufen (**83 Stück**):

| Kategorie | Intrinsics |
|---|---|
| Konsole | `Console::Write/WriteLine/ReadLine/WriteError*` |
| String-Roh | `String::get_Length/get_Item/Substring` |
| Zahlen | `Int64::ToString/Parse`, `Byte::ToString`, `Double::ToString/Parse`, `Boolean::Parse` |
| Mathematik | `Math::Sqrt`, `Math::Pow` |
| Speicher | `GC::Collect` |
| Prozess | `Environment::Exit` |
| Typinfo | `Object::GetType` |
| Zufall | `Random::Next/NextMax/NextRange/NextDouble` |
| Dateien | `File::ReadAllText/ReadAllLines/WriteAllText/Exists/Delete/OpenRead/OpenWrite` |
| Ordner | `Directory::CreateDirectory/Delete/Exists/GetFiles/GetDirectories` |
| Datei-Handles | `FileStream::LesenBytes/SchreibenBytes/PositionSetzen/LängeHolen/PositionHolen/Kann/HandleSchließen` |
| Pfade | `Path::Combine/GetFileName/GetExtension/GetDirectoryName` |
| Datum/Zeit | `DateTime/DateOnly/TimeOnly::GetNowTicks/FormatTicks` |
| Delegates | `Delegate::GetName/GetTarget/ToString` |
| Reflection | `Package::*`, `TypeInfo::*`, `MethodInfo::*`, `FieldInfo::*`, `PropertyInfo::*` (~40 dünne Metadaten-Leser) |

**Bewusst in HCS migriert** (kein Intrinsic mehr): `ToUpper`, `ToLower`,
`Contains`, `IndexOf`, `Replace`, `Trim`, `StartsWith`, `EndsWith`,
`Split`, `CompareTo`, `Char.Is*`, `Math.Abs(double)`, `Floor`, `Ceiling`,
`Round`, `Int32.ToString` – alles reine HCS-Implementierungen in der BCL.

## Basisklassenbibliothek und Bootstrapping

Die BCL ist **selbst in HCS geschrieben** (`bcl/System/*.hx`, 56 Klassen)
und wird mit dem Helix-Compiler selbst übersetzt:

```bash
helix build --lib bcl --name core --out libs/core.lib.hxa --no-src --no-bcl
```

`--no-bcl` ist das Bootstrapping-Signal: die BCL referenziert nichts
anderes (auch nicht sich selbst). Veröffentlicht wird sie als
`publish/<rid>/libs/core.lib.hxa`; die SDK-Suche (siehe [CLI.md](CLI.md))
findet sie immer dort – sie wird **nie** in Anwendungen eingebettet.

Typ-Hierarchie der BCL-Kernklassen:

```
Object
├── ValueType
│   ├── Int32, Int64, Byte, Double, Char, Boolean   (Brückenklassen)
│   ├── Enum → user-enums
│   └── user-structs
├── Delegate → user-delegates (+ Action/Func)
├── Exception → alle Ausnahmetypen
└── Array (statische Utility-Klasse)
```

## Generics — reifiziert

| Ebene | Mechanismus |
|---|---|
| Deklaration | `class List<T>` – FullName trägt den Suffix `List<T>`, Typparameter als Typ-Symbole |
| Instanziierung (gleiches Archiv) | `TypeSymbol.GenericInstance` kopiert Member und substituiert Typparameter (`SubstituteType`) |
| Instanziierung (fremdes Package) | Laufzeit: `ResolveRuntimeGeneric` lädt die Definition und ersetzt "T" in den Typverweis-Strings – Code wird geteilt, nicht dupliziert |
| Generische Methoden | Rumpf wird einmal kompiliert (dynamische VM); Signaturserialisierung schreibt Typparameter als "T", instanzierte Aufrufe verweisen über `GenericDefinition` zurück auf die Definition |
| Serialisierung | Typparameter-Positionen stehen als "T" in den `.hxt`-Signaturen; `FormatVersion` 3 führt `MethodDefinition.TypeParameters` ein |

## Delegates

- `delegate int Calculator(int a, int b);` → Typ mit `TypeFlags.Delegate` und
  einer Signatur-Methode `.invoke` – die komplette bestehende Typ-
  Serialisierung (auch für externe Archive und Reflection) wird wiederverwendet
- Jeder Delegat-Typ erbt implizit von `System.Delegate`
- Methodengruppen-Konvertierung im Binder (Signaturprüfung, kontra-/kovariant)
- Laufzeit: `HelixDelegate`-Objekt (Empfänger + Methode);
  `NewDelegate` (Opcode 47) erzeugt, `CallDelegate` (Opcode 48) ruft auf –
  der Dispatch läuft über die echte Methode, Brückenklassen für Primitives
- Der GC verfolgt das Empfänger-Target als Wurzelkette

## Reflection

- Metadatenquelle sind die `.hxt`-Definitionen im Archiv (keine separaten Daten)
- `Package.LoadPackage(path)` öffnet einen **eigenen** `ArchiveReader`
  außerhalb des Archiv-Sets → fremde Packages sind lesbar, aber nicht
  ausführbar; der laufende Kontext bleibt unverändert
- `Package.Current()` spiegelt das laufende Programm (Archiv 0)
- Handles sind Indizes in die Reflection-Registrierung der VM; die
  Wrapper-Instanzen (`TypeInfo`, `MethodInfo`, …) folgen dem
  `System.Type`-Muster: Feld 0 (bzw. 0/1) trägt das Handle
- ~40 Intrinsics lesen Name/Flags/Members direkt aus den Definitionen

## Semantische Entscheidungen

| Entscheidung | Begründung |
|---|---|
| structs **immutable** (nur get, Felder readonly, implizit sealed) | Unveränderliche Objekte können sicher geteilt werden → keine Copy-on-Assignment nötig (wie .NET-Strings). Mutable structs + Stack-Allokation bleiben v2 vorbehalten |
| `null` nur für Referenztypen | Der Binder prüft Zuweisungen an Wertetypen (enums, structs, Primitives) |
| `float` = `double` (v1) | 32-Bit-Gleitpunkt würde ein eigenes Opcode-Set brauchen; Alias hält die VM klein |
| int-Division durch 0 → Ausnahme, double → ±∞ | IEEE-754-Semantik für Gleitpunkt, C#-Semantik für Ganzzahlen |
| Keine vtable | Name+Signatur-Dispatch über die Vererbungskette; Überschatten ohne `override` ist verboten, deshalb ist die Suche eindeutig |
| Stapel-VM statt Register-VM | Einfach zu emittieren, zu debuggen und zu verstehen (Lernprojekt) |
| Quelltexte optional im Archiv | Debugger-Komfort (`list`, Fehleranzeige); `--no-src` für schlanke Deploy-Archive |

## Lambdas

Ein Lambda (`x => x * 2`) wird zur Kompilierzeit in eine **versteckte
statische Methode** (`<Lambda>N`, im umgebenden Typ) übersetzt; der
Ausdruck selbst wird zum `NewDelegate` auf diese Methode — identisch zur
Methodengruppen-Konvertierung, keine VM-Änderung. Die Parametertypen
stammen aus dem Delegat-Zieltyp (`.invoke`-Signatur): Der Binder bindet
Lambda-Argumente deshalb erst am Konvertierungspunkt (Delegat-Parameter
des Aufrufs, Zuweisung, Lokale, Rückgabe). Blockkörper werden wie
Methodenrümpfe gebunden (inkl. Rückgabe-Pfad-Prüfung). **Capture (v2.0):**
erfasste Variablen werden in eine compiler-generierte Display-Klasse
(`__Closure_N`) gehoben — das Lambda wird Instanz-Methode darauf, der
Delegat hält die Instanz als Target; `this` wandert mit (Feld `this0`).
Nicht erlaubt: `base` im Lambda-Körper (HX2180).

## Test-System

Test-Methoden tragen den **`test`-Modifikator**; eine `test`-Klasse macht
alle ihre Methoden automatisch zu Tests:

- **Normal-Build**: `test`-Member und `test`-Klassen werden nach dem
  Binden aus dem Typsystem entfernt — sie landen nicht im Archiv
- **Test-Modus** (`helix test`): die Anwendung wird **komplett**
  kompiliert (inkl. `Main`); der Binder erzeugt eine synthetische Klasse
  `__TestRunner` mit `Main`, die jeden Test als Delegat an
  `System.UnitTest.TestRunner.Add` übergibt und `RunAll()` als Exit-Code
  zurückgibt (Anzahl Fehlschläge). `Main` läuft beim Testlauf nicht.
- Assertions und Runner leben in der BCL (`System.UnitTest.*`) — der generierte
  Lauf nutzt Delegates (Methodengruppen → `Action`), keine Compiler-Magie
  im Rumpf
- `[Ignore("Grund")]` überspringt den Test: der generierte Lauf ruft
  `TestRunner.Skip` statt `Add`; die Zusammenfassung weist übersprungene
  Tests separat aus

## Mocks (compiler-generiert)

`new Mock<T>()` wird vom Binder erkannt und erzeugt eine Mock-Klasse
`__Mock_<T>`:

- **Interface**: implementiert alle Methoden (inkl. geerbter Interfaces)
- **Klasse**: Subklasse, die alle virtuellen/abstrakten Methoden der
  Kette überschreibt (nicht-virtuelle Methoden bleiben echt);
  parameterloser Konstruktor erforderlich, `sealed`/`static` abgelehnt
- Jede Mock-Methode: **Protokoll-Eintrag** (`"Methode(arg1, arg2)"`),
  dann Handler-Aufruf (falls per `Setup<M>(lambda)` gesetzt — der Binder
  generiert pro Methode einen **Delegattyp** `__Delegate_*` und ein
  typsicheres `Setup<M>`-Member), sonst Standardwert (`null`/`0`/`false`/
  `new T()` für structs)
- Mocks sind nur in `test`-Methoden instanziierbar (HX2170) und werden im
  Normal-Build mit entfernt; generierte Delegattypen ebenso
- `Verify` (BCL) prüft Protokolle: `Called`, `CallCount`, `Never`

## Bewusste Vereinfachungen

- Kein Threading, keine atomaren Operationen
- Kein JIT – reiner Interpreter (dafür deterministisch und portabel)
- `int → byte` ohne Bereichsprüfung
- Keine Constraints, keine Events, kein `IDisposable`-Muster
- Zahlenformatierung fix (InvariantCulture)

Diese Punkte sind als v2-Roadmap in [PLAN.md](PLAN.md) verzeichnet.
