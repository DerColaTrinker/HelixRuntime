# Helix 1.0 — Projektplan & Architektur

> Sprache, Architektur und CLI sind ausführlich dokumentiert:
> [Sprache](HCS-Referenz.md) · [Architektur](ARCHITEKTUR.md) ·
> [CLI](CLI.md) · [Bytecode](BYTECODE.md) · [Changelog](../CHANGELOG.md)

## 1. Vision

Helix ist eine eigene, kleine Laufzeitumgebung (VM) mit der
Programmiersprache **HCS (Helix-C#)** — bewusst als Lernprojekt angelegt
und an Java/.NET angelehnt. Ein Compiler übersetzt HCS-Quellcode (`.hx`)
in stapelbasierten Bytecode, der in ZIP-Archiven (`.hxa`) verpackt wird
und von der Runtime interpretiert wird — inklusive Mark-and-Sweep-GC,
Ausnahmen, Debugger und einem Unit-Test-System.

**Version 1.0** ist das Ziel dieser Phase: eine Sprache, in der sich
echte Programme schreiben, testen, dokumentieren und debuggen lassen.

## 2. Zentrale Entscheidungen

| Entscheidung | Begründung |
|---|---|
| C#/.NET als Implementierungssprache | Schnelle Entwicklung, gute Werkzeuge |
| Stapel-VM statt Register-VM | Einfach zu emittieren, debuggen, verstehen |
| Nur irreduzible Intrinsics in der VM | Alles Andere lebt in der BCL (HCS) |
| Mark-and-Sweep-GC (stop-the-world) | Einfach, korrekt, ausreichend für v1 |
| ZIP-Archiv `.hxa` (an JAR angelehnt) | Meta­daten + Bytecode + Quellen in einer Datei |
| Keine vtable — Dispatch per Name+Signatur | Überschatten ohne `override` ist verboten, daher eindeutig |
| `test`-Modifikator statt Test-Framework | Unit-Tests sind Sprachfeature (D-Stil); Test-Code wird im Normal-Build entfernt |
| Mocks compiler-generiert | Kein Laufzeit-Codegen nötig; Mock-Klassen sind normale Klassen |
| Lambdas ohne Capture (v1) | Versteckte statische Methoden + `NewDelegate` — keine VM-Änderung; Closures (Display-Klassen) folgen in 1.1 |
| Zuweisungen liefern ihren Wert | C#-Semantik: `while ((zeile = Read()) != null)` funktioniert |
| Bezeichner auf Englisch, Kommentare deutsch | Lernprojekt-Konvention |

## 3. Architektur

```
┌────────────────────────────────────────────────────────────────┐
│  CLI (helix)  new · build · run · debug · dump · test · doc    │
├────────────────────────────────────────────────────────────────┤
│  Compiler                       Runtime                        │
│  Lexer → Parser → Binder →      VM: Interpreter, Heap + GC,    │
│  Emitter                        Ausnahmen, Debugger, 141       │
│                                 Intrinsics                     │
├────────────────────────────────────────────────────────────────┤
│  .hxa-Archiv (ZIP): Manifest · .hxt-Typdefinitionen · Quellen   │
├────────────────────────────────────────────────────────────────┤
│  BCL: 75 Klassen — komplett in HCS geschrieben                 │
└────────────────────────────────────────────────────────────────┘
```

## 4. Was in 1.0 drin ist

### Sprache
- Klassen, Vererbung, Properties (auch Indexer), Operator-Overloading
- structs (immutable), enums, Interfaces (+ `foreach`-Protokoll)
- Reifizierte Generics: Klassen (`List<T>`) und Methoden (`Max<T>`) mit
  Typ-Inferenz
- Delegates (`System.Delegate`, `Action`/`Func`) und Lambdas
- String-Interpolation, bitweise Operatoren (`& | ^ ~ << >>`)
- Primitive: `byte`, `int`, `long`, `float`, `double`, `char`, `bool`,
  `string` — Konvertierungsmatrix `byte → int → long → double`
- Ausnahmen mit `finally` und `Exception.StackTrace`
- Zuweisungen als Ausdrücke (C#-Semantik)
- `using`-Blöcke (Desugaring zu try/finally mit `Close()`)

### Standardbibliothek (75 Klassen, komplett in HCS)
- Collections: `ArrayList`, `List<T>`, `Dictionary<K,V>`, `StringBuilder`
- IO: `File`, `Directory`, `Path`, Stream-System (`Stream`,
  `MemoryStream`, `FileStream`, Text-/Binary-Reader/Writer)
- Datum/Zeit: `DateTime`, `DateOnly`, `TimeOnly`, `TimeSpan` (Operatoren)
- `Console`, `Math`, `Random`, `Convert`, `Environment`, `GC`

### Unit-Tests (Teil der BCL — kein externes Framework)
- `test`-Modifikator für Methoden und Klassen (D-Stil)
- `System.UnitTest`: `Assert`, `AssertCollection`, `Verify`,
  `TestRunner`
- **Mocks** für Interfaces und Klassen (compiler-generiert, Protokoll,
  typsicheres `Bei<M>(lambda)`-Setup)
- `[Ignore]` / `[Timeout(ms)]`; `helix test` führt jeden Test in einer
  eigenen VM aus
- Test-Code landet nicht in der ausgelieferten `.hxa`

### Reflection & Dokumentation
- `///`-Dokumentation wird ins Archiv serialisiert; `helix doc`
  erzeugt Markdown daraus
- Attribute (eigene eingeschlossen), per Reflection lesbar
- `System.Reflection`: `Package`, `TypeInfo`, `MethodInfo`,
  `FieldInfo`, `PropertyInfo`, `AttributeInfo`

### Toolchain
- CLI: `new`, `build`, `run`, `debug`, `dump`, `test`, `doc`, `version`
- Debugger: Breakpoints, Schrittmodus, `locals`, Ausdrucksauswertung
- Fehlermeldungen mit Quellauszug und Caret-Zeile
- `publish.sh`/`publish.cmd`: eigenständige Distribution mit
  Bootstrapping (die BCL baut der eigene Compiler)

## 5. Archivformat (FormatVersion 4)

| Eintrag | Inhalt |
|---|---|
| `manifest.json` | Name, Version, Art (App/Bibliothek), EntryPoint, Abhängigkeiten |
| `classes/<Name>.hxt` | Typdefinition: Flags, Basis, Felder, Methoden (Signatur + **Bytecode** + Ausnahme-/Zeilentabelle), Properties, `///`-Doku, Attribute |
| `src/*.hx` | Quelltexte (optional, für Debugger) |
| `libs/*.lib.hxa` | eingebettete Bibliotheken (opt-in) |

- Referenz-Auflösung: eingebettet → `bin/libs/` → transitiv → BCL aus dem SDK
- Generische Instanzen werden **nicht** emittiert — die Runtime baut sie
  aus der Definition (`ResolveRuntimeGeneric`)
- `test`-Member und Mock-Klassen werden im Normal-Build entfernt

## 6. Garbage Collection

Mark-and-Sweep, stop-the-world, Schwellwert-triggered + `GC.Collect()`.
Roots: lokale Slots aller Frames, statische Felder, Delegat-Targets,
Debugger-Frames. Iteratives Marking (keine Rekursionsgrenze).

## 7. Intrinsics (141, nur Irreduzibles)

Konsole · String-Rohoperationen (`Length`/`get_Item`/`Substring`) ·
Zahlen-Parsing/Formatierung · `Math.Sqrt/Pow` · `GC.Collect` ·
`Environment.Exit` · `Object.GetType` · Random · Datei-/Ordner-
Operationen · Datei-Handles (FileStream) · `Path` · Datum/Zeit
(Ticks + Formatierung) · Delegat-Info · Reflection-Metadaten ·
Sockets (Connect/Listen/Accept/Send/Receive) · Prozess-Start ·
Generatoren (yield) · `Environment.GetEnvironmentVariable/GetOsName` ·
`Console.ReadKey` · `Stopwatch.GetTimestamp`.

**Bewusst migriert zu HCS:** `ToUpper/ToLower/Contains/IndexOf/Replace/
Trim/StartsWith/EndsWith/Split/CompareTo`, `char.Is*`, `Math.Abs/Floor/
Ceiling/Round`, `Int32.ToString`, `int.Parse` — alles reine HCS.

## 8. Roadmap 2.0 — „Helix verbindet"

Leitidee: 1.0 = Programme schreiben und testen · **2.0 = Programme
verbinden und teilen** (HTTP/JSON/Prozesse, Pakete).

| Feature | Ansatz | Status |
|---|---|---|
| **Capturing-Lambdas (Closures)** | Display-Klassen (`__Closure_N`), Lambda = Instanz-Methode, Delegat-Target = Instanz; `this0`-Feld; Parameter-Kopien im Prolog | ✅ erledigt |
| **Erweiterungsmethoden** | `public extension class X(string stg)` — Primary-Constructor-Stil, Empfänger = Parameter 0, Lowering zu statischem Call | ✅ erledigt |
| **LINQ-Stil-APIs** (`First/Where/Select/Count/…`) | `System.Linq.EnumerableExtensions` als extension-Klasse auf `IEnumerable<T>` (eager) | ✅ erledigt |
| **`out`/`ref`-Parameter** | Desugaring über `System.OutRef<T>`-Boxen (BCL) — die VM bleibt unberührt | ✅ erledigt |
| **`?.` und `??`** | Sprung-Weichen im Emitter (Null-Vergleich mit Eq), Bindung wie normale Member/Binär-Ops | ✅ erledigt |
| **`is`-Muster** (`if (x is Hund h)`) | Typprüfung + gecastete Variable im Then-Zweig (Dup/IsInst/CastClass/StLoc) | ✅ erledigt |
| **`var` (lokale Typ-Inferenz)** | `var liste = new List<int>();` — der Binder leitet den Typ vom Initializer ab | ✅ erledigt |
| **`?`-Nullable-Annotationen** | `string? name`, `Person? gefunden` — ausdrückliche Null-Zulässigkeit für Referenztypen (Parser + Binder) | ✅ erledigt (deklarativ) |
| **Ausdrucksbäume (`Expression<T>`)** | Lambdas bauen BCL-Knoten-Bäume statt Bytecode; Inspektion + Formatter + `Compile()` (Baum → HCS-Bytecode, das DynamicMethod-Äquivalent) | ✅ erledigt |
| **Operatoren + Konvertierungen** | C#-Syntax in jedem Typ (`operator +`, `implicit`/`explicit operator …`) — nutzerdefinierte Konvertierungen mit Vorrang vor den eingebauten Formen | ✅ erledigt |
| **yield-Iteratoren** | Lazy-Pull über eingefrorene VM-Frames; Where/Select/Take/Skip als Iterator-Methoden (Ketten = 1 Durchlauf) | ✅ erledigt |
| **JSON** (`JsonReader`/`JsonWriter`) | Reine HCS auf `Dictionary`/`List` — Baum aus 6 Knoten-Typen, Musterproben, LINQ-fähige Arrays | ✅ erledigt |
| **`Process.Start`** | 3 Intrinsics (Start/WaitForExit/ReadOutput) — Prozess mit umgeleiteter Ausgabe über Handles (OutputDataReceived sammelt parallel zum Warten, kein Pipe-Deadlock) | ✅ erledigt |
| **Sockets + Mini-HTTP** | Socket-Intrinsics (Blocking-Modell passt zur single-threaded VM) + TcpClient/TcpListener/NetworkStream/HttpClient in HCS — GET/chunked/POST | ✅ erledigt |
| **Paketmanager** (`helix add`) | Bibliothek wird bytecode-verifiziert, versioniert nach `libs/<name>-<version>.lib.hxa` installiert; der Build bettet alles aus `libs/` in die App-`.hxa` ein; Verifikation auch beim Laden (ArchiveSet) | ✅ erledigt |
| **Bytecode-Verifikation** | BytecodeVerifier: unbekannte Opcodes, Referenz-Indizes außerhalb der Tabellen, Sprungziele/Exception-Bereiche außerhalb des Codes — beim LADEN jedes Archivs | ✅ erledigt |
| Test-Runner: `--filter` | ✅ `helix test --filter <muster>` + Filter-Modus im generierten Runner (Exit 1 bei Fehlern) | ✅ erledigt |
| **`System.Activator`** (`CreateInstance`/`CreateInstance<T>`) | ✅ VM-Intrinsic (Typ auflösen, passenden Konstruktor wählen, Argumente wandeln); die generische Form löst der Binder zur Compile-Zeit auf (Typname als Literal, Generics sind typgelöscht) | ✅ erledigt |
| String.Trim: Whitespace (\n, \r, \t) | ✅ Trim kennt jetzt Leerraum wie in .NET | ✅ erledigt |

Reihenfolge: Closures ✅ → Erweiterungsmethoden ✅ → LINQ-Stil-APIs ✅ →
JSON → `out`/`?.`/`??`/`is` (gemeinsam) → Sockets/HTTP + `Process.Start`
→ Paketmanager.

### Kleine Restposten (beliebig einschiebbar)

| Feature | Ansatz |
|---|---|
| Struct-Gleichheit automatisch (`==` über Felder, records-Stil) | ✅ Binder-generierte `op_Equality`/`op_Inequality` für structs ohne eigene Operatoren (alle Instanz-Felder, Property-Backings zählen mit) |
| BCL: `Stack<T>`, `Queue<T>`, `HashSet<T>`, `IComparable<T>` + `List<T>.Sort()` | ✅ Reine HCS-Arbeit (HashSet linear ohne Hashing; Sort(compare)/SortBy(key) stabil via Sorter) |
| BCL: `String.PadLeft/PadRight/Reverse`, `Environment.GetEnvironmentVariable` | ✅ HCS bzw. 1 Intrinsic |
| `Stopwatch` (1 Intrinsic), `Console.ReadKey` (1 Intrinsic) | ✅ Kleine VM-Zugaben (Monoton-Uhr via GetTimestamp; ReadKey mit Injektions-Stream-Fallback) |
| `[Timeout]`-Familie ausbauen ([Repeat], [SkipOnOs] …) | ✅ `[Repeat(n)]` als generierte Wrapper-Methode (n Wiederholungen), `[SkipOnOs("os")]` als Laufzeit-Prüfung über das neue `Environment::GetOsName`-Intrinsic (Registrierung, RunN und Testliste); Primitive-Feld-Defaults 0/false wie in .NET |
| **Frame-Pool** (VM) | ✅ Frames nach der Ausführung wiederverwenden (Arrays geleert, GC-safe, LIFO-Limit 128) — Sortier-Frame-Overhead ~13× reduziert, Methodenaufrufe generell schneller |
| `helix doc`: pro Typ eine Datei + Index | ✅ Je Typ eine Markdown-Datei im Namespaces-Ordner (`docs/Demo/Point.md`) plus `index.md` mit verlinkter Typ-Tabelle; `--out <ordner>` (Default `docs/`) |

### Bewusst zurückgestellt

| Thema | Begründung |
|---|---|
| Verschachtelte Lambda-Bäume | Expression<Func<...>> im Körper des Baums — Compile() kann sie noch nicht ausführen |
| `default(T)` für Wert-Typ-Typ-Parameter | Generics sind typgelöscht — der VM fehlt die Typ-Argument-Information im Methodenrumpf (`FirstOrDefault<int>` auf leerer Sequenz liefert null statt 0; konkrete Arrays wie `new int[3]` defaulten seit 2.0 korrekt) |
| Threading / `async` | Größter VM-Umbau; Blocking-Modell reicht für die 2.0-Use-Cases |
| Regex | BCL-Aufwand ohne Kernnutzen |
| Selbst-Hosting (Compiler in HCS) | Eigenes Großprojekt |

## 9. Später (3.0+, bewusst zurückgestellt)

| Thema | Anmerkung |
|---|---|
| Events | Über die BCL (delegate-Felder + add/remove-Muster) |
| Constraints für Typparameter (`where T : …`) | Binder-Erweiterung |
| 32-bit `float` (echt) | Eigenes Opcode-Set; Alias dokumentiert |
| Threading | Größter Umbau (VM-Sicherheit, GC) |
| REPL | Komfort-Werkzeug |
| `publish.cmd` auf echter Windows-Hardware verifizieren | Review ist done, Lauf steht aus |

## 10. Qualitätsstandards (etabliert)

- **Tests**: 81 End-to-End-Tests (eigener Runner ohne NuGet) — jede
  Sprach- und BCL-Änderung kommt mit einem Test. Dazu die BCL-Unit-Tests
  in HCS (`bcl/Tests/`, per `helix test bcl/Tests`): die Standardbibliothek
  testet sich in ihrer eigenen Sprache.
- **Konventionen**: Bezeichner englisch, Kommentare und Fehlermeldungen
  deutsch; ein Typ pro Datei (BCL); HCS-Dateien unter `bcl/` bzw. `src/`
- **Dogfooding**: neue Features werden direkt in Beispielen und
  Test-Fixtures genutzt (das Adressbuch-Beispiel hat die
  Zuweisungs-Semantik und `File.OpenAppend` hervorgebracht)
