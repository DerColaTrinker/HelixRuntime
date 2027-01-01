# Changelog

Alle nennenswerten Änderungen an Helix/HCS. Das Projekt folgt
[Semantic Versioning](https://semver.org/).

## Unreleased (2.0 in Arbeit)

### Sprache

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
