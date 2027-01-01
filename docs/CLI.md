# Helix CLI – Werkzeugreferenz

Das Kommandozeilen-Tool `helix` verwaltet den kompletten Zyklus:
Projekt anlegen → bauen → ausführen → debuggen → inspizieren → testen.

Sprache: [HCS-Referenz.md](HCS-Referenz.md) · Architektur:
[ARCHITEKTUR.md](ARCHITEKTUR.md)

---

## Installation

### Veröffentlichte Toolchain (empfohlen)

```bash
# Linux/macOS
./publish.sh linux-x64          # → publish/linux-x64/helix + libs/core.lib.hxa

# Windows
publish.cmd win-x64             # → publish\win-x64\helix.exe + libs\core.lib.hxa
```

Das Skript baut die Toolchain als **Single-File-Binary** und kompiliert die
BCL nach `publish/<rid>/libs/core.lib.hxa`. Das Verzeichnis ist damit eine
komplette, portable SDK-Installation.

### In der Entwicklung

```bash
dotnet build Helix.sln
dotnet run --project src/Helix.Cli -- <befehl> ...
```

Alle Beispiele unten zeigen `helix <befehl>` – in der Entwicklung
entspricht das `dotnet run --project src/Helix.Cli -- <befehl>`.

---

## Befehlsübersicht

| Befehl | Beschreibung |
|---|---|
| `helix new <name> [--lib]` | Neues Projekt anlegen |
| `helix build [pfad] [optionen]` | Projekt kompilieren |
| `helix run <archiv> [-- args]` | Programm ausführen |
| `helix debug [pfad\|archiv]` | Interaktiver Debugger |
| `helix dump <archiv> [--code]` | Archivinhalt anzeigen |
| `helix test [pfad]` | Tests kompilieren und ausführen |
| `helix version` | Version anzeigen |
| `helix help` | Hilfe anzeigen |

Gemeinsame Konvention: `--` trennt Optionen von **Programmargumenten**
(die landen in `Main(string[] args)`).

---

## helix new

```bash
helix new Hallo                 # Anwendung:  Hallo/src/Main.hx
helix new MeineLib --lib        # Bibliothek: MeineLib/src/MeineLib.hx
```

Erzeugt ein Projektverzeichnis mit Vorlage (deutsche Kommentare) und
nennt die nächsten Schritte. Existiert das Verzeichnis schon, bricht der
Befehl ab.

---

## helix build

```bash
helix build                     # Projekt im aktuellen Verzeichnis
helix build pfad/zum/projekt    # anderes Verzeichnis
```

| Option | Wirkung |
|---|---|
| `--lib` | Als Bibliothek bauen (`.lib.hxa`, kein Einstiegspunkt nötig) |
| `--name <name>` | Archivname (Standard: Projektordner-Name) |
| `--out <datei>` | Ausgabepfad (Standard: `bin/<name>.hxa` bzw. `.lib.hxa`) |
| `--ref <datei>` | Referenz auf ein Package (mehrfach möglich) |
| `--embed` | Referenzierte Bibliotheken **in das Archiv einbetten** |
| `--bcl <datei>` | Pfad zur BCL (`core.lib.hxa`) überschreiben |
| `--no-bcl` | BCL NICHT einbinden (Bootstrapping der BCL selbst) |
| `--no-src` | Quelltexte nicht ins Archiv legen (schlankes Deploy) |

**Projekt-Konventionen (keine Projektdatei nötig):**

```
MeinProjekt/
├── src/                # alle .hx-Dateien (rekursiv) → Quellcode
├── libs/               # *.lib.hxa → Referenzen für den Build
├── tests/              # Tests für "helix test" (optional)
└── bin/                # Build-Ausgabe
    └── MeinProjekt.hxa
```

Ohne `src/` werden alle `.hx`-Dateien des Projektordners kompiliert
(`bin/`, `obj/`, `libs/` ausgenommen) – für Mini-Skripte bequem.

Fehler erscheinen mit Code, Position, Quellauszug und Caret-Zeile:

```
src/Main.hx(10,13): Fehler HX2051: 'break' ist nur innerhalb einer Schleife
oder eines switch erlaubt.

    break;
    ^^^^^^
```

---

## helix run

```bash
helix run bin/Hallo.hxa
helix run bin/Hallo.hxa -- argument1 argument2    # → args in Main
helix run                                         # neuestes Archiv aus bin/
helix run pfad/zum/projekt                        # Komfort: baut zuerst, dann run
```

| Option | Wirkung |
|---|---|
| `--bcl <datei>` | BCL-Pfad überschreiben |

Die Laufzeit lädt automatisch: eingebettete Bibliotheken → `bin/libs/`
(neben dem Archiv) → deren **transitive** Abhängigkeiten (aus dem
Manifest) → die BCL. Eine externe Kopie überschreibt eine eingebettete
gleichen Namens (Hotfix-Verhalten).

**Exit-Codes:** `0` = Erfolg, `1` = unbehandelte Ausnahme/Laufzeitfehler,
sonst der `int`-Rückgabewert von `Main` bzw. `Environment.Exit(code)`.

---

## helix debug

```bash
helix debug                     # baut das aktuelle Projekt und startet den Debugger
helix debug pfad/projekt
helix debug bin/Hallo.hxa       # Archiv direkt debuggen (Bibliotheken: nein)
```

Startet den **interaktiven REPL-Debugger**. Befehle:

| Befehl | Wirkung |
|---|---|
| `b <datei.hx>:<zeile>` / `b <Typ::Methode>` | Haltepunkt setzen (z. B. `b src/Main.hx:12` oder `b Demo.Program::Main`) |
| `bl` / `breakpoints` | Haltepunkte auflisten |
| `d <nr>` / `delete` | Haltepunkt löschen |
| `r` / `run` | Programm starten |
| `c` / `continue` | Weiterlaufen bis zum nächsten Haltepunkt |
| `s` / `step` | Einzelschritt **hinein** |
| `n` / `next` | Einzelschritt **über** (Aufrufe überspringen) |
| `f` / `finish` | Aktuelle Methode zu Ende laufen lassen |
| `bt` / `backtrace` | Aufrufstapel anzeigen |
| `locals` | Alle lokalen Variablen des aktuellen Frames |
| `p <ausdruck>` / `print` | Ausdruck auswerten (z. B. `p liste.Count`) |
| `l` / `list` | Quelltext um die aktuelle Stelle anzeigen |
| `q` / `quit` | Debugger beenden |

Der Debugger rootet die sichtbaren Frames im GC – angehaltene Objekte
werden also nicht eingesammelt, während man sie inspiziert.

---

## helix dump

```bash
helix dump bin/Hallo.hxa
helix dump bin/Hallo.hxa --code     # zusätzlich Bytecode je Methode
```

Zeigt Manifest, alle Typen mit Modifier/Basisklasse/Membern und – mit
`--code` – den Bytecode (`IL_xxxx:`), Methoden- und Typverweise je Klasse.
Nützlich, um das Format zu verstehen oder kompilierte Signaturen zu prüfen.

---

## helix test

```bash
helix test                       # Projekt: src/ + tests/ zusammen
helix test pfad/projekt
helix test pfad/zur/datei.hx     # Datei + alle .hx im selben Ordner
```

Führt **Unit-Tests** aus: statische Methoden mit dem `test`-Modifikator
(bzw. alle Methoden einer `test`-Klasse). Die Bibliothek `System.UnitTest`
(Assert, AssertCollection, Verify, Mocks) ist Teil der BCL:

```hx
using System.UnitTest;

test public static void AddiertKorrekt()
{
    Assert.Equal(4, Rechner.Add(2, 2));
}
```

- Die **komplette Anwendung wird kompiliert** (inkl. `Main`); der Testlauf
  führt nur die Tests aus — `Main` läuft nicht
- Der Compiler erzeugt den Testlauf: jede Test-Methode wird in einer
  **eigenen VM** ausgeführt (ein Fehler/Hänger stoppt die übrigen nicht;
  statischer Zustand wird pro Test neu aufgebaut)
- `[Timeout(ms)]` bricht einen hängenden Test nach der Frist ab
- Ausgabe: `✓ Name` / `✗ Name — Grund` / `⊘ Name — übersprungen` + Zusammenfassung
- **Exit-Code = Anzahl fehlgeschlagener Tests** (0 = alles bestanden)
- `test`-Member werden im Normal-Build (`helix build`) **nicht** ins
  Archiv kompiliert

| Option | Wirkung |
|---|---|
| `--bcl <datei>` | BCL-Pfad überschreiben (enthält auch die Testklassen) |
| `--ref <datei>` | zusätzliche Referenzen |

---

## helix version / help

```bash
helix version           # Versionsnummer der Toolchain
helix help              # Befehlsübersicht
helix help <befehl>     # (Kurzform der Übersicht)
```

---

## Bibliotheken und Referenzen

### Ein Bibliotheksprojekt

```bash
helix new Mathe --lib
cd Mathe && helix build          # → bin/Mathe.lib.hxa
```

### Verwendung in einer Anwendung

```bash
mkdir -p libs && cp ../Mathe/bin/Mathe.lib.hxa libs/
helix build                      # libs/*.lib.hxa werden automatisch referenziert
```

oder explizit: `helix build --ref ../Mathe/bin/Mathe.lib.hxa`

**Einbetten statt mitliefern:** `helix build --embed` kopiert die
referenzierten Bibliotheken **ins Archiv** – eine einzige Datei, die
überall läuft. Zur Laufzeit gewinnt trotzdem eine externe Kopie unter
`bin/libs/` (Hotfix ohne Neubau).

**Transitive Abhängigkeiten:** Jedes Package vermerkt im Manifest, welche
Bibliotheken es benötigt (Name + Version). Die Runtime lädt fehlende
Abhängigkeiten automatisch aus `bin/libs/` nach – die Anwendung muss nur
ihre direkten Referenzen mitliefern.

**Die BCL ist immer ausgeschlossen:** `core.lib.hxa` gehört zur Toolchain
und wird nie referenziert oder eingebettet; die VM lädt sie aus dem SDK.

### Suche nach der BCL (in dieser Reihenfolge)

1. `--bcl <datei>` (explizit)
2. Umgebungsvariable `HELIX_BCL` (Datei **oder** Ordner)
3. Verzeichnis des `helix`-Programms (`libs/core.lib.hxa`) – SDK-Fall
4. Verzeichnis der Anwendung (mitgeführte Kopie)
5. Aktuelles Verzeichnis

---

## Fehlercodes

Fehler folgen dem Muster `HX<4-stellig>`, gruppiert nach Phase:

| Bereich | Phase | Beispiele |
|---|---|---|
| HX0001–0003 | Archiv/Ein-/Ausgabe | Archiv beschädigt, Formatversion falsch („neu bauen“) |
| HX1001–1002 | Lexer/Parser | Unerwartetes Zeichen, Syntaxfehler („X erwartet, aber Y gefunden“) |
| HX2001–2039 | Binder: Typen/Member | Doppelte Typen, fehlender Rumpf, Modifier-Regeln, Basisklassenkonflikte |
| HX2040–2045 | Binder: Typauflösung | „Typ X wurde nicht gefunden“ |
| HX2050–2059 | Binder: Anweisungen | `break` außerhalb von Schleifen, `finally`-Regeln, switch-Regeln |
| HX2060–2079 | Binder: Ausdrücke | Unbekannter Name, Typfehler in Operatoren, ungültige Zuweisung |
| HX2080–2099 | Binder: Member/Aufrufe | Member nicht gefunden, mehrdeutiger Aufruf, Aufruf nicht möglich |
| HX2100–2149 | Binder: Weiteres | Interfaces, foreach, params, optionale Parameter |
| HX2150–2157 | Binder: struct/Generics/Delegates | set in structs, Typargument-Fehler, Delegat-Signaturen |

Alle Fehler zeigen Position, Quellauszug und Caret-Zeile. `helix build`
gibt nach den Fehlern die Gesamtzahl aus und bricht mit Exit-Code 1 ab.

---

## Ein Rundgang (von null auf laufendes Programm)

```bash
./publish.sh linux-x64                          # 1) Toolchain bauen
export PATH="$PWD/publish/linux-x64:$PATH"

helix new Notizen                               # 2) Projekt
cd Notizen

# 3) Etwas Programmieren …
cat > src/Main.hx <<'EOF'
using System;

namespace Notizen
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var notizen = new List<string>();
            notizen.Add("Erste Notiz");
            foreach (string n in notizen)
            {
                Console.WriteLine($"- {n}");
            }
        }
    }
}
EOF

helix build                                     # 4) Bauen
helix run bin/Notizen.hxa                       # 5) Ausführen
helix debug bin/Notizen.hxa                     # 6) Debuggen (b src/Main.hx:12, r, p notizen.Count)
helix dump bin/Notizen.hxa --code               # 7) Inspectieren
```

### Bibliothek + Reflection als Mini-Beispiel

```bash
helix new Werkzeuge --lib && cd Werkzeuge && helix build
mkdir -p ../Notizen/libs && cp bin/Werkzeuge.lib.hxa ../Notizen/libs/
cd ../Notizen && helix build
# In Main.hx: using System.Reflection;
# Package werkzeuge = Package.LoadPackage("bin/../libs/Werkzeuge.lib.hxa");
# Console.WriteLine(werkzeuge.GetTypeCount());
```
