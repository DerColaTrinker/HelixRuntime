namespace Helix.Compiler;

/// <summary>
/// Optionen eines Kompilierungslaufs: Welche Quelldateien, welche
/// Referenz-Bibliotheken, wohin soll das Archiv geschrieben werden?
/// </summary>
public sealed class CompilerOptions
{
    /// <summary>Pfade der HCS-Quelldateien (auch relative Pfade wie "src/Main.hx").</summary>
    public List<string> SourceFiles { get; set; } = new();

    /// <summary>Pfade der referenzierten .lib.hxa-Bibliotheken.</summary>
    public List<string> ReferencePaths { get; set; } = new();

    /// <summary>true = Bibliothek bauen (.lib.hxa), false = Anwendung (.hxa).</summary>
    public bool AsLibrary { get; set; }

    /// <summary>
    /// Test-Modus ("helix test"): [Test]-Methoden bleiben erhalten und der
    /// Compiler erzeugt einen Lauf, der alle Tests ausführt. Im Normal-Build
    /// werden [Test]-Member dagegen aus dem Archiv entfernt.
    /// </summary>
    public bool TestMode { get; set; }

    /// <summary>Name des Archivs (Dateiname ohne Endung).</summary>
    public string ArchiveName { get; set; } = "App";

    /// <summary>Zielpfad der Ausgabedatei.</summary>
    public string OutputPath { get; set; } = "bin/App.hxa";

    /// <summary>Quelltexte mit ins Archiv packen (für den Debugger).</summary>
    public bool IncludeSource { get; set; } = true;

    /// <summary>
    /// Basisverzeichnis zum Auflösen relativer Quellpfade (Standard: aktuelles Verzeichnis).
    /// </summary>
    public string? BaseDirectory { get; set; }

    /// <summary>Bibliotheken, die ins Archiv eingebettet werden (--embed).</summary>
    public List<string> EmbeddedLibPaths { get; set; } = new();

    /// <summary>Abhängigkeiten (Name + Version) für das Manifest (transitive Referenzen).</summary>
    public List<(string Name, string Version)> Dependencies { get; set; } = new();
}
