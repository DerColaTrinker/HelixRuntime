# HelixRuntime

**Helix** ist eine eigene, kleine Laufzeitumgebung (VM) mit eigener
Programmiersprache **HCS (Helix-C#)** – bewusst als Lernprojekt angelegt und
an Java/.NET angelehnt. Ein Compiler übersetzt HCS-Quellcode (`.hx`) in einen
einfachen, stapelbasierten Bytecode, der in ZIP-Archiven (`.hxa`) verpackt
wird und von der Helix-Runtime interpretiert wird – inklusive
Mark-and-Sweep-Garbage-Collection, Ausnahmen und einem interaktiven
Debugger.

> Alle Kommentare im Quellcode sind auf Deutsch, damit das Projekt gut zum
> Lernen geeignet ist. Dokumentation: [Sprache](docs/HCS-Referenz.md) ·
> [Architektur](docs/ARCHITEKTUR.md) · [CLI](docs/CLI.md) ·
> [Bytecode](docs/BYTECODE.md) · [Plan/Roadmap](docs/PLAN.md).

## Bestandteile

| Baustein | Beschreibung |
|---|---|
| `src/Helix.Compiler` | Lexer, Parser, semantische Analyse (Binder) und Bytecode-Emitter für HCS |
| `src/Helix.Runtime` | Die VM: Bytecode-Interpreter, Heap mit Mark-and-Sweep-GC, Typsystem, Intrinsics |
| `src/Helix.Cli` | Das Kommandozeilen-Tool `helix`: `new`, `build`, `run`, `debug`, `dump`, `test` |
| `src/Helix.Common` | Geteiltes Format: Opcodes, `.hxa`/`.hxt`-Reader und Writer |
| `bcl/` | Basisklassenbibliothek – komplett in HCS geschrieben (`System.Object`, `Console`, `Math`, `Exception`, `ArrayList`, …) |
| `tests/` | HCS-Testprogramme + eigener Test-Runner (ohne NuGet-Pakete) |

## Schnellstart

Voraussetzung: .NET SDK 10 (oder neuer).

```bash
# Toolchain bauen und veröffentlichen (erzeugt publish/linux-x64 bzw. publish/win-x64)
./publish.sh            # unter Windows: publish.cmd

# Projekt anlegen, bauen, ausführen
publish/linux-x64/helix new Hallo
cd Hallo
../publish/linux-x64/helix build
../publish/linux-x64/helix run bin/Hallo.hxa
# → Hallo, Helix!
```

In der Entwicklung geht auch alles direkt über `dotnet`:

```bash
dotnet build Helix.sln
dotnet run --project src/Helix.Cli -- new Hallo
dotnet run --project src/Helix.Cli -- build Hallo
dotnet run --project src/Helix.Cli -- run Hallo/bin/Hallo.hxa
```

## Ein erster Blick auf HCS

Mehr Beispiele liegen unter [`examples/`](examples) und lassen sich direkt
mit der CLI bauen und starten:

| Beispiel | Zeigt |
|---|---|
| `HalloWelt` | Das kleinste Programm |
| `Fibonacci` | Schleifen, Rekursion |
| `Vererbung` | Klassen, `virtual`/`override`, Polymorphie |
| `Adressbuch` | **Streams + `using`, structs, Mocks, `test`-Tests, Lambdas, Interpolation** |

```hx
using System;

namespace Demo
{
    public class Greeter
    {
        private int counter;

        // Auto-Property
        public string Name { get; set; }

        // Vollständige Property mit Logik
        public int Zaehler
        {
            get { return this.counter; }
        }

        public Greeter(string name)
        {
            this.Name = name;
        }

        // Virtuelle Methode mit Override in Unterklassen
        public virtual string Build(int n)
        {
            return "Hallo " + this.Name + " (" + n + ")";
        }

        public void Increase()
        {
            this.counter = this.counter + 1;
        }
    }

    public class Program
    {
        public static void Main()
        {
            Greeter g = new Greeter("Helix");
            g.Increase();
            Console.WriteLine(g.Build(g.Zaehler));
            Console.WriteLine(g);           // ruft ToString() virtuell auf
        }
    }
}
```

### Dokumentation

| Dokument | Inhalt |
|---|---|
| [docs/HCS-Referenz.md](docs/HCS-Referenz.md) | Die Sprache: Typen, Operatoren, Klassen, structs, enums, Interfaces, Generics, Delegates, Ausnahmen, BCL, Reflection |
| [docs/ARCHITEKTUR.md](docs/ARCHITEKTUR.md) | Compiler-Pipeline, Archivformat, VM (Bytecode, GC, Debugger), Intrinsics, Bootstrapping |
| [docs/CLI.md](docs/CLI.md) | Das `helix`-Tool: alle Befehle, Optionen, Debugger-REPL, Bibliotheken, Fehlercodes |
| [docs/BYTECODE.md](docs/BYTECODE.md) | Opcodes und Ausführungsmodell im Detail |
| [docs/PLAN.md](docs/PLAN.md) | Entwurf, Entscheidungen und Roadmap |

**Sprachumfang:** Klassen mit Vererbung, structs (immutable), enums,
Interfaces, reifizierte Generics (`List<T>`, `Dictionary<K,V>`, generische
Methoden), Delegates (+ `Action`/`Func`, Basisklasse `System.Delegate`),
String-Interpolation, Ausnahmen mit `finally` (inkl. `Exception.StackTrace`),
Datum/Zeit, Datei-IO, Stream-System, Reflection über Packages,
`Span<T>` (sichere Puffer-Sichten), bitweise Operatoren,
Datei-Streams (`FileStream` + `using`-Blöcke), `TimeSpan`/Datum-Arithmetik
+ `Path` (plattformkorrekt), `///`-Dokumentation +
Attribute (per Reflection lesbar), Unit-Tests
(`test`-Modifikator + `helix test` + `[Ignore]`), Mocks für Interfaces
und Klassen (compiler-generiert), Lambdas (`x => x * 2`),
`long`/`byte`/`double`/`char`.

Alle Befehle der CLI (`new`, `build`, `run`, `debug`, `dump`, `test`) samt
Optionen, Projekt-Konventionen (`src/`, `libs/`, `bin/`, `tests/`),
Bibliotheks-Handling (`--ref`, `--embed`, transitive Abhängigkeiten), dem
Debugger-REPL und den Fehlercodes sind in [docs/CLI.md](docs/CLI.md)
dokumentiert.

## Das .hxa-Archiv

ZIP-basiert (an JAR angelehnt) mit `manifest.json`, einer
`.hxt`-Typdatei pro Klasse (`classes/`, Metadaten + Bytecode + Debug-Infos)
und optional den Quelltexten (`src/`). Bibliotheken heißen `*.lib.hxa` und
haben keinen Entry-Point. Details: [docs/BYTECODE.md](docs/BYTECODE.md).

## Tests

```bash
dotnet run --project tests/System.UnitTests
```

Der Runner kompiliert die BCL in-process, führt alle Tests in der VM aus
und prüft die erwarteten Ausgaben – **46 Tests** in drei Gruppen:
Compiler-Unit-Tests, End-to-End-Programme und Debugger-Szenarien (bewusst
ohne NuGet-Abhängigkeiten, damit das Projekt auch offline baut).

## Lizenz

MIT – siehe [LICENSE](LICENSE).
