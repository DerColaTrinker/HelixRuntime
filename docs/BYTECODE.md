# Helix-Bytecode und Archivformat

Dieses Dokument beschreibt die Dateiformate zwischen Compiler und Runtime.
Genau diese Ebene (`Helix.Common`) ist der "Vertrag" zwischen beiden Seiten –
wie bei Java die .class-Dateien zwischen javac und der JVM.

---

## Das Archiv (.hxa)

Ein `.hxa` ist ein ZIP-Archiv (an JAR angelehnt):

| Eintrag | Bedeutung |
|---|---|
| `manifest.json` | Name, Version, Typ (`app`/`lib`), Entry-Point, Compiler-Version |
| `classes/<VollerKlassenname>.hxt` | Pro Klasse eine Binärdatei: Metadaten + Bytecode + Debug-Infos |
| `src/<Pfad>` | Optional die Quelltexte (für `helix debug list`) |
| `libs/<Name>.lib.hxa` | Eingebettete Bibliotheken (nur bei `--embed`) |

Beispiel `manifest.json`:

```json
{
  "formatVersion": 1,
  "name": "Hallo",
  "version": "1.0.0",
  "kind": "app",
  "entryPoint": "Hallo.Program::Main",
  "compiler": "Helix 0.1.0",
  "includeSource": true
}
```

**Anwendung vs. Bibliothek:** Anwendungen heißen `<name>.hxa` und haben einen
Entry-Point. Bibliotheken heißen `<name>.lib.hxa` und haben keinen. `helix run`
lehnt Bibliotheken mit klarer Meldung ab.

## Die Typdatei (.hxt)

Kleine binäre Datei pro Klasse, alles Little-Endian, Strings mit
7-Bit-Längenpräfix:

```
"HXT1"                     4 Bytes Signatur
Typname, Flags (u16), Basistyp-Verweis
Felder[]                   Name, Typverweis, Flags, optional Konstante
Methoden[]                 Name, Rückgabetyp, Flags, Parametertypen,
                           LocalCount, MaxStack,
                           Body (0 = abstrakt/extern, 1 = Bytecode),
                           Ausnahmetabelle[], Zeilentabelle[],
                           lokale Variablennamen[], Quelldateien[]
Properties[]               Name, Typ, Flags, Getter-Name, Setter-Name
Typverweis-Tabelle[]       dedupliziert; Opcodes verweisen per Index
String-Tabelle[]           dedupliziert; LdcStr/CallIntr verweisen per Index
Methoden-Referenzen[]      (Typverweis, Name, Parametertypen)
Feld-Referenzen[]          (Typverweis, Name)
```

Debug-Infos (Zeilentabelle, lokale Namen) liegen **in der Typdatei** – eine
Klasse ist damit mit einem einzigen Lesevorgang komplett geladen (lazy).

## Typverweise

Typverweise sind einfache Strings: `int`, `bool`, `string`, `object`,
`void`, `Demo.Program`, `int[]`, `Demo.Person[]`. Die Runtime löst sie über
das Archiv-Set (Anwendung + Bibliotheken + BCL) auf.

## Der Bytecode

Stapelbasiert. Jede Instruktion: 1 Opcode-Byte + Operanden. Die Operanden
sind absolute Offsets bzw. Indizes in die Tabellen der Typdatei.

### Instruktionstabelle

| Opcode | Wert | Operanden | Wirkung |
|---|---|---|---|
| `Nop` | 0 | – | nichts |
| `Pop` | 1 | – | obersten Wert verwerfen |
| `Dup` | 2 | – | obersten Wert duplizieren |
| `LdcI4` | 3 | int32 | Ganzzahl laden |
| `LdcStr` | 4 | u32 | String aus Tabelle laden |
| `LdcNull` | 5 | – | null laden |
| `LdLoc` | 6 | u16 | lokale Variable laden |
| `StLoc` | 7 | u16 | in lokale Variable speichern |
| `LdArg` | 8 | u16 | Parameter laden (0 = this bei Instanzmethoden) |
| `StArg` | 9 | u16 | Parameter überschreiben |
| `Add` | 10 | – | Addition; bei Strings Verkettung |
| `Sub`/`Mul`/`Div`/`Mod` | 11–14 | – | Arithmetik (int) |
| `Neg` | 15 | – | Vorzeichenwechsel |
| `Eq`/`Ne` | 16–17 | – | gleich/ungleich (Wert bei Primitives/Strings) |
| `Lt`/`Gt`/`Le`/`Ge` | 18–21 | – | Vergleich (int) |
| `Br` | 22 | u32 | Sprung (absolutes Ziel) |
| `BrTrue`/`BrFalse` | 23–24 | u32 | bedingter Sprung (Wert wird gepoppt) |
| `LdFld` | 25 | u32 | Instanzfeld lesen (poppt Empfänger) |
| `StFld` | 26 | u32 | Instanzfeld schreiben |
| `LdSFld` | 27 | u32 | statisches Feld lesen |
| `StSFld` | 28 | u32 | statisches Feld schreiben |
| `NewArr` | 29 | u32 | Array erzeugen (poppt Länge) |
| `LdElem`/`StElem` | 30–31 | – | Array-Element lesen/schreiben |
| `LdLen` | 32 | – | Array-Länge |
| `NewObj` | 33 | u32 | Objekt erzeugen + Konstruktor ausführen |
| `Call` | 34 | u32 | nicht-virtueller Aufruf (statisch, `base.`) |
| `CallVirt` | 35 | u32 | virtueller Aufruf (Dispatch ab Laufzeitklasse) |
| `Ret` | 36 | – | Rückkehr (bei nicht-void: Wert oben) |
| `Throw` | 37 | – | Ausnahme werfen |
| `CastClass` | 38 | u32 | Umwandlung (schlägt fehl → InvalidCastException) |
| `IsInst` | 39 | u32 | Typprobe `is` → bool |
| `CallIntr` | 40 | u32 | Runtime-Intrinsic über Namen aus String-Tabelle |
| `LdcTrue`/`LdcFalse` | 41–42 | – | bool-Konstanten |
| `Dup2` | 45 | – | oberste zwei Werte duplizieren (compound Indexer) |
| `LdcI8` | 46 | int64 | 64-Bit-Ganzzahl (long) laden |
| `NewDelegate` | 47 | u32 | Delegat erzeugen (poppt Empfänger bei Instanzmethoden) |
| `CallDelegate` | 48 | – | Delegat aufrufen (poppt Delegat + Argumente) |
| `And`/`Or`/`Xor` | 49–51 | – | bitweise Verknüpfung (int/long; byte/char promoted) |
| `Not` | 52 | – | bitweises Nicht (unär, `~x`) |
| `Shl`/`Shr` | 53–54 | – | Verschiebung; `>>` signenerhaltend, Breite maskiert (31/63) |

### Methoden-Dispatch

Der Compiler notiert beim `CallVirt` die deklarierte Methode (Typ + Name +
Parametertypen). Die VM sucht die Methode **ab der tatsächlichen Laufzeitklasse
des Empfängers** aufwärts durch die Vererbungskette – deshalb braucht es
keine vtable: Überschatten ohne `override` ist verboten, Name + Signatur
sind in der Kette eindeutig.

### Ausnahmen

Jede Methode hat eine Tabelle `(tryStart, tryEnd, handlerStart, Stapeltiefe,
catchTyp)`. Beim Werfen sucht die VM im aktuellen Frame den **kleinsten**
umschließenden try-Bereich mit passendem catch-Typ, bereinigt den Stapel auf
die gespeicherte Tiefe, legt die Ausnahme oben ab und springt zum Handler.
Passt nichts, poppt der Frame und der Vorgänger ist dran; ganz ohne Handler
endet das Programm mit Exit-Code 1 und einem Stack Trace.

### Virtuelle Dispatch-Regeln für externe Methoden

`extern`-Methoden haben keinen Bytecode; die VM ruft das Intrinsic
`Typ::Methode` aus der Intrinsics-Tabelle auf (z. B. `System.Console::WriteLine`).
So verbindet sich die BCL mit der nativen Runtime.

## Garbage Collection

Der Heap führt alle `HelixObject`s (Instanzen + Arrays) in einer Liste:

1. **Trigger:** Liste erreicht den Schwellwert (4096 Objekte) oder `GC.Collect()`.
2. **Mark:** iterative Markierung von den Roots (alle Frames: Locals + Stapel,
   statische Felder initialisierter Typen, Temp-Roots der VM).
3. **Sweep:** unmarkierte Objekte werden verworfen; Mark-Bits zurückgesetzt.

Strings sind unveränderlich und werden von der .NET-GC verwaltet – eine
bewusste Vereinfachung dieses Lernprojekts.
