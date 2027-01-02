# Changelog

Alle nennenswerten Änderungen an Helix/HCS. Das Projekt folgt
[Semantic Versioning](https://semver.org/).

## 2.0.0 — 2027-01-02

### Sprache

- **`var` (lokale Typ-Inferenz):** `var liste = new List<int>();` — der
  Binder leitet den Typ vom Initializer ab; in for- und foreach-Köpfen
  ebenfalls (foreach übernimmt den Element-Typ). Fehlerfälle wie in C#:
  ohne Initializer (HX2188), Lambda-Initializer (HX2190), `null`
  (HX2191). Nur lokale Variablen, nicht für Felder/Parameter.
- **`?`-Nullable-Annotationen:** `string? name`, `Person? gefunden`,
  `List<int>? cache`, `int[]? feld` — ausdrückliche Null-Zulässigkeit
  für Referenz-Typen; Wertetypen werden abgelehnt (HX2192). In dieser
  Version deklarativ (Null-Zulässigkeit ist die Norm), Syntax reserviert
  für spätere Null-Analysen.
- **`Process.Start` (System.Diagnostics):** externe Programme über
  Handles — Start(fileName, arguments), WaitForExit() (Exit-Code) und
  ReadOutput() (gesammelte Standard-Ausgabe). Die VM leitet stdout um und
  sammelt über OutputDataReceived parallel zum Warten (kein
  Pipe-Puffer-Deadlock bei viel Ausgabe).
- **Paketmanager (`helix add`):** installiert eine Bibliothek
  (.lib.hxa) ins Projekt — bytecode-verifiziert (siehe unten), name +
  Version aus dem Manifest, versioniert abgelegt als
  `libs/<name>-<version>.lib.hxa` (--force zum Aktualisieren). Der Build
  bettet alles aus `libs/` automatisch in die App-`.hxa` ein — `helix run
  bin/app.hxa` läuft damit standalone. Bei mehreren Versionen derselben
  Bibliothek in `libs/` fangen die Typnamen-Konflikte beim Laden.
- **Bytecode-Verifikation beim Laden:** der BytecodeVerifier prüft jedes
  Archiv auf Strukturfehler — unbekannte Opcodes, Referenz-Indizes
  außerhalb der String-/Typ-/Feld-/Methoden-Tabellen, abgeschnittene
  Operanden, Sprungziele und Exception-Bereiche außerhalb des Bytecodes.
  ArchiveSet.Create reiht die Fehler in die Archiv-Fehler ein (CLI-Build,
  Tests und VM-Laden schlagen hart fehl statt manipulierte Archive
  auszuführen).
- **`helix test --filter <muster>`:** führt nur Tests aus, deren Name das
  Muster enthält (Substring) — Filter-Modus im generierten Runner
  (Exit 1 bei mindestens einem Fehler) plus Filterung in der CLI
  (Ignorierte-Meldung mitgefiltert).
- **Test-Attribute `[Repeat(n)]` und `[SkipOnOs("os")]`:** `[Repeat(3)]`
  lässt einen Test dreimal laufen (generierte Wrapper-Methode — wirkt im
  Sammellauf wie im Einzellauf der CLI), `[SkipOnOs("linux")]` überspringt
  einen Test zur Laufzeit, wenn das Betriebssystem passt (⊘-Zeile, Zählung
  als übersprungen, im Sammellauf wie in der Testliste der CLI — dort
  erscheint der Test als IGNORED-Zeile und wird gar nicht erst gestartet).
  Grundlage ist das neue Intrinsic `Environment::GetOsName` ("windows",
  "linux", "osx", "unknown").
- **Primitive-Feld-Defaults wie in .NET:** Felder von Primitives (int,
  long, double, bool, char, byte) starten mit 0/false statt null —
  Instanz- wie statische Felder; Referenz-Felder bleiben null. Ohne
  Initializer verhielten sich Zähler-Felder sonst still falsch
  ("null + 1").
- **`helix doc` pro Typ + Index:** der Doc-Generator schreibt je Typ eine
  Markdown-Datei in den Namespaces-Ordner (`docs/Demo/Point.md`) plus
  `index.md` mit verlinkter Typ-Tabelle (Art + Kurzbeschreibung) pro
  Namespace; `--out <ordner>` setzt das Ziel (Default `docs/`).
- **Bezeichner auf Englisch (Rest-Sweep):** die generierte Mock-API heißt
  jetzt `Log()` (vorher `Protokoll()`, Handler-Felder `handler…` statt
  `bei…`) — **Bruch** für Code, der `mock.Protokoll()` aufruft; die
  generierten Test-Runner-Methoden heißen `RunN` (vorher `FühreN`), und
  die Test-Programme der Suite nutzen durchgehend englische Bezeichner
  (deutsche Kommentare, Meldungen und Ausgaben bleiben).
- **BCL-Unit-Tests in HCS (`bcl/Tests/`):** die BCL testet sich in ihrer
  eigenen Sprache — 83 Tests über Collections (List/Dictionary/Stack/
  Queue/HashSet inkl. Stabilität des Sortierens und LIFO/FIFO-Reihen-
  folge), String, StringBuilder, LINQ (inkl. Lazy-Beweise über einen
  unbegrenzten Generator), yield (eingefrorene Frames, this-Capture,
  yield break), JSON (Parse/TryParse/Roundtrip), IO (Datei/Streams/
  Directory/Path, using bei Ausnahmen), Stopwatch/Environment, Reflection,
  Activator (Instanzen zur Laufzeit, mit und ohne Konstruktor-Argumente)
  und Math/Convert. Lauf: `helix test bcl/Tests`. Neue Konvention: Ordner
  namens `Tests/` in einem Projekt enthalten die HCS-Unit-Tests und werden
  vom Lib-/App-Build ausgeschlossen; die Suite führt die BCL-Tests als
  eigenen End-to-End-Test aus.
- **Array-Element-Defaults wie in .NET:** `new int[3]` startet bei 0,
  `new bool[2]` bei false (konkrete Element-Typen; Typ-Parameter bleiben
  wegen typgelöschter Generics null — siehe zurückgestellt).
- **`helix doc` räumt auf:** `<summary>`-Tags aus ///-Texten werden beim
  Rendern entfernt (beide Quell-Stile erzeugen sauberes Markdown).
- **`System.Activator` (`CreateInstance` / `CreateInstance<T>`):** Instanzen
  zur Laufzeit — nach Typnamen (parameterlos oder mit Konstruktor-
  Argumenten via `params object[]`) und generisch als
  `CreateInstance<T>(...)`. Die generische Form löst der Binder zur
  Compile-Zeit auf (er backt den vollen Typnamen als Literal ein —
  Generics sind typgelöscht). Als VM-Intrinsic: Typ auflösen, passenden
  Konstruktor wählen (Überladungen per Probe-Wandlung), Argumente
  wandeln (Primitive mit impliziten Erweiterungen byte/char→int→long→
  double, Referenz-Typen über Klassenhierarchie und Interfaces,
  `object` nimmt alles an), Konstruktor ausführen. Fehler:
  `InvalidOperationException` (Typ unbekannt), die neue
  `MissingMethodException` (kein passender Konstruktor) und
  `ArgumentException` (Argument passt nicht zum Parameter).
- **Fix: `params` über Archivgrenzen:** das params-Flag wurde beim Import
  externer Methoden nicht aus den serialisierten Flags übernommen —
  params-Methoden aus Bibliotheken scheiterten an der Überladungsprüfung.
  Dazu der C#-Tie-Break: die Normalform (explizite Argumente) schlägt die
  leere params-Form bei Gleichstand.
- **Bezeichner-Sweep im Compiler/CLI:** die letzten deutschen Bezeichner
  in src/ auf Englisch (LaufenderProzess → RunningProcess,
  ProzessStarten → ProcessStart, delegat* → delegate*,
  StandardWertFür → DefaultValueFor, PruefeMethode → VerifyMethod,
  EmitBreitenKonvertierung → EmitWideningConversion, …). Deutsche
  Kommentare, Meldungen und Ausgaben bleiben.
- **String.Trim: Leerraum wie in .NET** — Trim entfernt jetzt auch
  Zeilenumbrüche und Tabs (vorher nur Leerzeichen).
- **Frame-Pool (VM):** Methodenaufrufe geben ihre Frames nach der
  Ausführung in einen LIFO-Pool zurück (Limit 128) statt Locals- und
  Stapel-Arrays neu zu allozieren. Beim Zurückgeben werden die Arrays
  GELEERT (keine alten Referenzen — GC-safety), beim Renten bei Bedarf
  vergrößert; Generator-Frames (yield) nehmen nicht teil (sie werden
  geparkt). Wirkung: die n log n Vergleichs-Frames der Sortierung
  verlieren ~13× an Overhead (normalisiert auf Where+Count: Verhältnis
  8-9 statt 116 — über 3 Läufe stabil); Methodenaufrufe generell
  (Prädikate, Rekursion, ToString) laufen spürbar schneller. Der Grund
  für die Größenordnung: ohne Pool lief der Mark-and-Sweep-GC wegen der
  Millionen Array-Allokationen ständig über hundertetausende Objekte —
  der GC-Druck, nicht die Allokationszeit, dominierte.
- **Kleine Restposten:** `Stack<T>` (LIFO), `Queue<T>` (FIFO-Ringpuffer),
  `HashSet<T>` (lineare Menge ohne Hashing) und `IComparable<T>` in
  System.Collections; `List<T>.Sort(compare)`/`SortBy(key)` (stabil via
  Sorter); `String.PadLeft/PadRight/Reverse`; `Environment.GetEnvironmentVariable`;
  `System.Diagnostics.Stopwatch` (Start/Stop/Reset/Restart,
  ElapsedTicks/Milliseconds über die Monoton-Uhr) und `Console.ReadKey()`.
  **Struct-Gleichheit automatisch (records-Stil):** Structs ohne eigene
  Operatoren bekommen `op_Equality`/`op_Inequality` vom Binder generiert
  (Feld-für-Feld-Vergleich, Property-Backings zählen mit) — `==`/`!=`
  funktionieren damit ohne manuelle Operatoren. BCL jetzt 128 Klassen.
- **LINQ-Schnellpfade für `Count()`/`Last()`:** Auf einer `List<T>` sind
  beide O(1) (Count-Property bzw. Indexer statt kompletter Durchläufe —
  `Last()` auf 100k Elementen: ~300 ms -> ~0 ms); für alle anderen
  Sequenzen bleibt der foreach-Fallback. Drei Begleitfixes, die der
  Fast-Path aufdeckte: das `is`-Muster verlor generische Typargumente
  (`is List<T>` kam als `is List` beim Binder an — der Parser nutzt jetzt
  `WrittenName`); die VM konnte typgelöschte generische `is`-Ziele nicht
  prüfen (in einer generischen Klasse ist der TypRef "List<T>" mit
  Typparameter — die Basis entscheidet über den Namen der konkreten
  Instanz) und generische Delegat-Typen (`is Action<string>`) prüften
  gar nicht (Basis-Delegat entscheidet, zur Laufzeit typgelöscht).
- **LINQ-Sortierung überarbeitet (OrderBy/ThenBy):** `ThenBy` hängt nur
  noch eine Schlüssel-Stufe an (O(1), Cache-Invalidierung) — materialisiert
  wird EINMAL mit EINEM stabilen Sortierlauf über einen Composite-Comparer
  (Stufe 0 primär, Stufe 1 als Tiebreak, … statt einer kompletten
  Re-Sortierung pro ThenBy). Bei genau einer Stufe vergleicht das Lambda
  den Selektor direkt ohne Stufen-Dispatch-Frame. Mehrfache Iteration
  kommt aus dem Cache. Gemessen (normalisiert auf Where+Count): OrderBy
  gleichauf mit der alten eager-Version, OrderBy+ThenBy ~10 % besser.
  Experimentell gemessen und verworfen: Keys einmal pro Element cachen und
  geboxt vergleichen (Schwartzian-Transform) — in dieser VM ~3× langsamer
  als Selector-Aufrufe pro Vergleich (GC-Druck der geboxten Keys und
  Box-Indirektion schlagen die gesparten Frames).
- **`yield return`/`yield break` (Iteratoren):** Methoden mit Iterator-
  Rückgabetyp (IEnumerable<T>/IEnumerator<T>) liefern Elemente lazy —
  die VM friert den laufenden Frame ein und setzt ihn bei MoveNext an
  derselben Stelle fort (beliebiger Kontrollfluss im Iterator funktioniert:
  foreach/while/if, `yield break` beendet vorzeitig). Where/Select/Take/
  Skip sind jetzt Iterator-Methoden: LINQ-Ketten laufen in EINEM Durchlauf
  ohne Zwischenlisten, First/Take brechen früh ab (lazy wie in .NET —
  `liste.Where(...)` führt erst bei der Iteration etwas aus; Materialisierung
  über ToList/ToArray oder Terminal-Operationen). Fehlercodes: HX2196
  (yield außerhalb eines Iterators), HX2197 (Elementtyp passt nicht),
  HX2200 (return mit Wert im Iterator).
- **`out`/`ref`-Parameter:** Werte an den Aufrufer zurückgeben —
  Inline-Deklaration (`out int x`), bestehende Variable (`out x`), ref
  mit Lesen+Schreiben (`ref wert`). Desugaring über eine
  `System.OutRef<T>`-Box: die Methode schreibt in `Value`, der Emitter
  kopiert nach dem Aufruf den Box-Wert in die Ziel-Variable — die VM
  bleibt unberührt (keine By-Ref-Semantik nötig).
- **`??` (Null-coalescing):** `name ?? "standard"` — der rechte Wert bei
  `null`-links, Kurzschluss (links nur einmal ausgewertet); der
  Ergebnis-Typ ist der von links (oder rechts, wenn dorthin
  konvertierbar).
- **`?.` (Null-conditional):** `person?.Name`, `person?.Begruessen()` —
  `null` bei `null`-Empfänger, für Felder, Properties, Methoden-Aufrufe
  und Ketten (jede Stufe kann abbrechen).
- **`is`-Muster:** `if (form is Kreis k)` — Typprüfung und gecastete
  Variable in einem; die Variable ist im Then-Zweig sichtbar.
- **Operatoren und Konvertierungen:** Operator-Überladungen mit der
  C#-Syntax in jedem Typ (`operator +`, `operator <<`, `operator &`,
  `++`/`--` …) — **implicit/explizite Konvertierungen** inklusive:
  `implicit operator Fracht(int kg)` wird bei Zuweisungen und Argumenten
  automatisch angewendet (Kosten 2, nach allen eingebauten Formen);
  `explicit operator double(Fracht f)` nur per Cast — nutzerdefinierte
  Konvertierungen haben Vorrang vor den eingebauten Formen. Der Emitter
  erzeugt statische op_-Aufrufe statt CastClass.
- **BCL-Operatoren ergänzt:** `DateTime + TimeSpan`, `DateTime -
  TimeSpan`, `DateTime - DateTime → TimeSpan` sowie `TimeSpan * double`,
  `TimeSpan / double` und `TimeSpan / TimeSpan → double` — die
  arithmetischen Operatoren der Datums-/Zeit-Typen (Vergleiche und
  TimeSpan ± TimeSpan gab es bereits seit 1.0).
- **Primitive-Aliase:** `Int32`, `Int64`, `Double`, `Char`, `Boolean`,
  `Byte` und `String` sind jetzt dieselben Typen wie die Schlüsselwörter
  (`int`, `long`, `double`, …) — wie in C#. Zuweisungen (`Int32 x = 5;`),
  Operatoren, Casts und Member (`Int32.Parse("42")`, `l.ToString()`)
  verhalten sich genau wie bei den Primitives; gleichnamige Nutzertypen
  behalten Vorrang. Damit erreicht: `long`/`byte` nutzen ihre bislang
  unerreichbaren Brückenklassen (System.Int64/System.Byte).
- **Erweiterungsmethoden (`extension class`):** Neue public Methoden
  auf bestehenden Typen — Empfänger als Parameter am Klassenkopf
  (`public extension class X(string stg)`), C#-14-Stil. Lowering zu
  statischem Call (keine VM-Änderung); generische Empfänger
  (`IEnumerable<T>`) unifizieren Typparameter automatisch; private
  Methoden sind statische Helfer; Instanz-Member gewinnen vor
  Erweiterungen; Sichtbarkeit über `using`. Diagnosen HX2181–HX2185.
- **Capturing-Lambdas (Closures):** Lambdas erfassen äußere Variablen —
  gelesen und geschrieben; Mutationen bleiben außen sichtbar und werden
  zwischen mehreren Lambdas derselben Methode geteilt (.NET-Semantik).
  Die erfassten Variablen leben in einer compiler-generierten
  Display-Klasse (`__Closure_N`), das Lambda wird Instanz-Methode darauf
  (keine VM-Änderung — `NewDelegate` trägt die Instanz als Target).
  `this` wird mit erfasst; erfassbare Parameter, Schleifen- und
  catch-Variablen eingeschlossen. `base` im Lambda-Körper ist nicht
  erlaubt (HX2180). Display-Klassen tauchen weder in `helix doc` noch
  in `System.Reflection.Package.GetTypes()` auf.

### Sprache

- **Ausdrucksbäume (`Expression<T>`):** Lambdas an
  `Expression<Func<…>>`/`Expression<Action<…>>` erzeugen keinen Bytecode,
  sondern einen inspizierbaren Baum aus BCL-Knoten
  (`System.Linq.Expressions`) — typgeprüft, .NET-Semantik. Knoten:
  Parameter, Constant, Binary (19 Operatoren), Unary, Conditional,
  Member, Call, Invoke, Index, New, NewArray, TypeBinary, Lambda — alle
  unveränderlich mit get-only Properties; `ExpressionFormatter.Format`
  liefert die Debug-Ansicht. Erfasste Variablen erscheinen .NET-artig
  als Member über die Display-Constant. **`Compile()`** übersetzt den
  Baum einmal in HCS-Bytecode; der Delegat läuft mit voller VM-
  Performance, erfasste Variablen bleiben live. Blockkörper (HX2187) und
  verschachtelte Lambda-Bäume sind noch nicht dabei.
  Basis für O/R-Mapper und Code-Generierung.
- **`System.Reflection.Emit` (BCL):** Das Bytecode-Emission-System liegt
  in der BCL, nicht in der VM: Die VM stellt nur rohe Intrinsics bereit
  (DynamicMethodBuilder: Op-Emission mit Operand-Formen, Label-Fixups,
  Referenz-Tabellen, CreateDelegate); die HCS-Klassen `DynamicMethod`
  und `OpCode` (55 Opcodes, Werte = die VM-Nummern) kapseln sie.
  `RuntimeTreeCompiler.Compile` (BCL, in HCS) walkt die Knoten typsicher
  per is/Cast und erzeugt den Bytecode — der Compile()-Pfad läuft
  komplett in der BCL.

### Standardbibliothek

- **Namespace-Änderung (Bruch):** `IEnumerable<T>`/`IEnumerator<T>` liegen
  jetzt in `System.Collections` — der Namespace `System.Collections.Generic`
  existiert nicht mehr. Die non-generischen Varianten (`IEnumerable`,
  `IEnumerator`) sind entfallen; `ArrayList` ebenfalls (die typsichere
  `List<T>` ist der Nachfolger — eigene Sammlungen implementieren
  `IEnumerable<object>` bzw. direkt den konkreten Elementtyp).

- **`System.Linq.EnumerableExtensions`:** LINQ-Erweiterungsmethoden für
  jedes `IEnumerable<T>` — `First`, `FirstOrDefault`, `Last`, `Where`,
  `Select<R>`, `Count`, `Any`, `All`, `Contains`, `ToList`, `ToArray`
  (eager, als BCL-Erweiterungsklasse in reinem HCS; 76 Klassen).
- **Sortieren und Mengen:** `OrderBy`/`ThenBy` (stabil, mit
  `OrderedSequence<T>` als Zwischenschritt, Schlüsseltypen
  int/long/string/double) sowie `Concat`, `Union`, `Except`, `Zip`,
  `Distinct`, `Reverse`, `Take`, `Skip` — BCL jetzt 87 Klassen.
- Erweiterungsmethoden auf `IEnumerable<T>` sind der erste BCL-Nutzer
  des `extension`-Sprachfeatures.
- Bindungs-Fixes, die dabei zutage traten: generische Instanz-Typen mit
  Typparameter-Argumenten (`List<T>` im Methodenrumpf) und
  Func-Varianten (`Func<T, TResult>`) lösen jetzt unabhängig vom
  Namespace-Import auf; generische Instanz-Shells bekommen nachträglich
  geladene Interfaces (Import-Reihenfolge); externe Delegat-Importe
  wählen die aritätspassende Variante; Lambdas binden bei
  Delegat-Überladungen probeweise an die passende Signatur; erfassende
  Delegat-Aufrufe (`keySelector(x)`) markieren ihre Variable als genutzt;
  Display-Klassen tragen typ-qualifizierte Namen (keine Kollisionen
  zwischen Bibliothek und Anwendung); virtuelle Dispatche matchen
  Typparameter-Signaturen strukturell (typgelöscht).

- **`System.Json`:** JSON lesen und schreiben, komplett in HCS —
  `JsonReader.Parse`/`TryParse` (rekursiver Abstieg mit
  Positionsangaben bei Fehlern) und `JsonWriter.Write`/`WriteIndented`
  über einem Baum aus sechs Knoten-Typen (`JsonNull`, `JsonBool`,
  `JsonNumber`, `JsonString`, `JsonArray`, `JsonObject`). Musterproben
  (`is JsonObject obj`) lesen den Baum, `JsonArray` ist
  `IEnumerable<JsonValue>` (foreach + LINQ direkt auf dem Array),
  `JsonObject` erhält die Einfüge-Reihenfolge der Member. BCL jetzt
  115 Klassen. Dabei generische Interface-Implementierung repariert:
  die erwartete Signatur wird mit den Typ-Argumenten der Instanz
  substituiert (`IEnumerable<JsonValue>` verlangt
  `IEnumerator<JsonValue>`, nicht die rohe Definition) —
  `SubstituteType` instanziert rohe generische Definitionen in
  Member-Typen jetzt mit der Umgebungssubstitution.
- **`System.Net` (Sockets + HTTP):** TCP über rohe VM-Intrinsics
  (Connect/Listen/Accept/Send/Receive über Handles, DualMode für
  IPv4/IPv6) — die Protokoll-Ebene liegt komplett in HCS:
  `Socket` (roh), `TcpClient`/`TcpListener` (Verbindung +
  Accept), `System.IO.NetworkStream` (vollwertiger Stream — Textleser
  und rohe Bytes teilen ihn, der Textleser liest ohne Vorausblick) und
  `System.Net.Http.HttpClient`/`HttpResponse` (HTTP/1.1 GET/POST mit
  Content-Length, chunked Transfer-Encoding und Antworten ohne
  Längenangabe; `Connection: close` pro Anfrage; UTF-8-Kodierung in
  beide Richtungen; `SocketException` bei Fehlern). BCL jetzt 122
  Klassen. Damit verbunden drei langfristige Bugs, die erst der
  Netzwerk-Alltag aufdeckte: (1) Intrinsic-Ausnahmen waren nie per
  `catch` fangbar — der Wurf aus dem IntrinsicThrowSignal-catch heraus
  übersprang die Handler-Suche des aktuellen Frames; jetzt durchlaufen
  beide Signal-Arten denselben Handler-Durchlauf. (2) `break`/`continue`
  führten ALLE finallys des Stapels aus — auch solche, die der Sprung
  gar nicht verlässt (`using { while { break } }` schloss die
  Verbindung mitten im Lesen); jetzt werden nur die finallys innerhalb
  des Sprungziels ausgeführt, und `continue` springt wieder zu dessen
  eigenem Ziel. (3) out/ref-Desugaring funktionierte nur, wenn
  OutRef<T> aus dem Quellcode kam — bei Bibliotheks-Archiven war die
  Box-Instanz beim Binden der Parameter noch eine leere Shell; das
  Value-Feld wird jetzt nach dem Füllen der Instanzen nachgetragen.

## 1.0.0 — erste vollständige Version

Die erste Version, in der sich echte Programme schreiben, testen und
dokumentieren lassen: komplette Sprache, IO, Unit-Tests mit Mocks,
Reflection und Debugger.

### Sprache

- Klassen mit Vererbung (`virtual`/`override`/`abstract`/`sealed`),
  Properties (auch Indexer), Operator-Overloading
- **structs** (unveränderlich, `null`-frei) und **enums**
- **Interfaces** (+ Vererbung) mit `foreach`-Protokoll
- **Generics** reifiziert: `List<T>`, `Dictionary<K,V>`, generische
  Methoden mit Typ-Inferenz
- **Delegates** (+ `System.Delegate`-Basisklasse, `Action`/`Func`) und
  **Lambdas** (`x => x * 2`, Blockkörper)
- **String-Interpolation** (`$"Hallo {name}"`)
- **Bitweise Operatoren** (`& | ^ ~ << >>`)
- Primitive: `byte`, `int`, `long`, `float`, `double`, `char`, `bool`,
  `string` (Konvertierungsmatrix `byte → int → long → double`)
- Ausnahmen mit `finally`, `Exception.StackTrace`, Hierarchie in der BCL
- Wert-/Referenzsemantik über `System.ValueType`-Hierarchie

### Standardbibliothek (75 Klassen, komplett in HCS)

- Collections: `ArrayList`, `List<T>`, `Dictionary<K,V>`, `StringBuilder`
- **IO**: `File`/`Directory`, Stream-System (`Stream`, `MemoryStream`,
  **FileStream**, Text-/Binary-Reader/Writer), `Path`
- **Datum/Zeit**: `DateTime`, `DateOnly`, `TimeOnly`, `TimeSpan`
  (mit Operatoren)
- `Console`, `Math`, `Random`, `Convert`, `Environment`, `GC`

### Tests (Teil der BCL — kein externes Framework)

- `test`-Modifikator für Methoden und Klassen (D-Stil)
- `Assert`, `AssertCollection`, `Verify` in `System.UnitTest`
- **Mocks** für Interfaces und Klassen (compiler-generiert, mit
  Protokoll und typsicherem Setup)
- `[Ignore]` und `[Timeout(ms)]`; `helix test` führt jeden Test in
  einer eigenen VM aus
- Test-Code landet nicht in der ausgelieferten `.hxa`

### Reflection & Dokumentation

- `///`-Dokumentation wird ins Archiv serialisiert
- Attribute (auch eigene) — per Reflection lesbar
- `System.Reflection`: `Package`, `TypeInfo`, `MethodInfo`, …
- `helix doc` erzeugt Markdown aus dem Archiv

### Toolchain

- `helix new/build/run/debug/dump/test/doc/version`
- Interaktiver Debugger (Breakpoints, Schrittmodus, Ausdrucksauswertung)
- Fehlermeldungen mit Quellauszug und Caret-Zeile
- Paket-Format `.hxa`/`.lib.hxa` mit transitiven Referenzen, Einbetten
  (`--embed`), FormatVersion 4
- Selbst-Anpassung (Bootstrapping): die BCL wird vom eigenen Compiler
  gebaut; `publish.sh`/`publish.cmd` liefern eine eigenständige
  Distribution
