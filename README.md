# HelixRuntime

**Helix** ist eine eigene, kleine Laufzeitumgebung (VM) mit eigener
Programmiersprache **HCS (Helix-C#)** – bewusst als Lernprojekt angelegt und
an Java/.NET angelehnt. Ein Compiler übersetzt HCS-Quellcode (`.hx`) in einen
einfachen, stapelbasierten Bytecode, der in ZIP-Archiven (`.hxa`) verpackt
wird und von der Helix-Runtime interpretiert wird – inklusive
Mark-and-Sweep-Garbage-Collection, Ausnahmen und einem interaktiven
Debugger.

> Alle Kommentare im Quellcode sind auf Deutsch, damit das Projekt gut zum
> Lernen geeignet ist. Architektur und Entwurf sind in
> [docs/PLAN.md](docs/PLAN.md) dokumentiert.

## Bestandteile

| Baustein | Beschreibung |
|---|---|
| `src/Helix.Compiler` | Lexer, Parser, semantische Analyse (Binder) und Bytecode-Emitter für HCS |
| `src/Helix.Runtime` | Die VM: Bytecode-Interpreter, Heap mit Mark-and-Sweep-GC, Typsystem, Intrinsics |
| `src/Helix.Cli` | Das Kommandozeilen-Tool `helix`: `new`, `build`, `run`, `debug` |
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

Mehr Beispiele liegen unter [`examples/`](examples) (HalloWelt, Fibonacci,
Vererbung) und lassen sich direkt mit der CLI bauen und starten.

```hx
using System;

namespace Demo
{
    public class Gruesser
    {
        private int zaehler;

        // Auto-Property
        public string Name { get; set; }

        // Vollständige Property mit Logik
        public int Zaehler
        {
            get { return this.zaehler; }
        }

        public Gruesser(string name)
        {
            this.Name = name;
        }

        // Virtuelle Methode mit Override in Unterklassen
        public virtual string Bilde(int n)
        {
            return "Hallo " + this.Name + " (" + n + ")";
        }

        public void Erhoehe()
        {
            this.zaehler = this.zaehler + 1;
        }
    }

    public class Program
    {
        public static void Main()
        {
            Gruesser g = new Gruesser("Helix");
            g.Erhoehe();
            Console.WriteLine(g.Bilde(g.Zaehler));
            Console.WriteLine(g);           // ruft ToString() virtuell auf
        }
    }
}
```

### Sprachumfang v1

- Klassen mit **Vererbung** (`virtual`, `override`, `abstract`, `sealed`)
- **Modifier** für Klassen und Member: `public`, `private`, `internal`,
  `protected`, `static`, `readonly`, `const`, `extern`
- **Properties** (Auto-Properties und mit get/set-Blöcken, auch Indexer)
- Felder, Methoden (auch Überladungen), Konstruktoren (`: base(...)`)
- Grundtypen `int`, `bool`, `string`, `object`, `void` sowie Arrays (`int[]`)
- Kontrollfluss: `if/else`, `while`, `for`, `break`, `continue`, `return`
- Ausnahmen: `throw`, `try`/`catch`
- Operatoren: arithmetisch, vergleichend, logisch mit Kurzschluss,
  Zuweisung (auch `+=`, `++`, `--`), `is`, Casts, String-Verkettung mit `+`

Bewusst noch **nicht** enthalten (Roadmap in docs/PLAN.md): Delegates,
Pointer, Generics, Interfaces, structs, Enums.

## Die CLI

```
helix new <name> [--lib]      Projektskelett erzeugen (src/Main.hx)
helix build [pfad]            Kompilieren -> bin/<name>.hxa
    --lib                     Als Bibliothek (.lib.hxa) bauen
    --embed                   Referenzierte Bibliotheken ins Archiv einbetten
    --ref <datei.lib.hxa>     Bibliothek explizit referenzieren (mehrfach möglich)
    --bcl <datei>             Pfad zur Basisklassenbibliothek überschreiben
    --name / --out            Archivname / Ausgabepfad überschreiben
    --no-src                  Quelltexte nicht ins Archiv packen
helix run <app.hxa> [-- arg1 arg2]    Ausführen (Exit-Code = Rückgabe von Main)
helix debug <app.hxa>         Interaktiver Debugger
helix dump <archiv> [--code]  Archivinhalt und Bytecode anzeigen
helix version | help          Version / Hilfe
```

Konventionen statt Projektdatei: Quellcode liegt unter `src/` (oder direkt im
Ordner), referenzierte Bibliotheken unter `libs/`, Ausgaben unter `bin/`.
Nach dem Build werden referenzierte Bibliotheken nach `bin/libs/` kopiert –
mit `--embed` wandern sie stattdessen ins Archiv (Ein-Datei-Verteilung).

## Debugger (REPL)

```
b <datei.hx>:<zeile>    Breakpoint setzen (auch: b Typ::Methode)
bl / d <nr>             Breakpoints auflisten / löschen
r / c                   Starten / fortsetzen
s / n / f               Schritt (hinein) / über / bis Rückkehr
bt                      Aufrufkette (Backtrace)
locals                  Lokale Variablen
p <ausdruck>            Ausdruck auswerten (z. B. p liste.Count)
l                       Quelltext um die aktuelle Stelle anzeigen
q                       Beenden
```

## Das .hxa-Archiv

ZIP-basiert (an JAR angelehnt) mit `manifest.json`, einer
`.hxt`-Typdatei pro Klasse (`classes/`, Metadaten + Bytecode + Debug-Infos)
und optional den Quelltexten (`src/`). Bibliotheken heißen `*.lib.hxa` und
haben keinen Entry-Point. Details: [docs/BYTECODE.md](docs/BYTECODE.md).

## Tests

```bash
dotnet run --project tests/Helix.Tests
```

Der Runner kompiliert die BCL und alle Testprogramme aus `tests/programs/`
in-process, führt sie in der VM aus und prüft die erwarteten Ausgaben.

## Lizenz

MIT – siehe [LICENSE](LICENSE).
