namespace Helix.Common;

/// <summary>
/// Das Manifest eines .hxa-Archivs (wird als manifest.json gespeichert).
/// Es beschreibt das Archiv: Name, Version, Typ und optional den Entry-Point.
/// </summary>
public sealed class ArchiveManifest
{
    /// <summary>Formatversion des Archivs (aktuell immer 1).</summary>
    public int FormatVersion { get; set; } = HelixFormat.FormatVersion;

    /// <summary>Name des Archivs, z. B. "MeineApp" oder "core" (Basisklassenbibliothek).</summary>
    public string Name { get; set; } = "";

    /// <summary>Frei wählbare Versionsangabe, z. B. "1.0.0".</summary>
    public string Version { get; set; } = "1.0.0";

    /// <summary>Art des Archivs: Anwendung oder Bibliothek.</summary>
    public ArchiveKind Kind { get; set; } = ArchiveKind.Application;

    /// <summary>
    /// Entry-Point einer Anwendung im Format "Namespace.Typ::MethodenName".
    /// Bei Bibliotheken null. Wenn null, sucht die Runtime eine statische
    /// Methode namens "Main".
    /// </summary>
    public string? EntryPoint { get; set; }

    /// <summary>Version der Toolchain, die das Archiv erzeugt hat.</summary>
    public string? Compiler { get; set; }

    /// <summary>Gibt an, ob die Quelltexte mit im Archiv liegen.</summary>
    public bool IncludeSource { get; set; }

    /// <summary>Abhängigkeiten: welche Bibliotheken werden benötigt?</summary>
    public List<DependencyRef> Dependencies { get; set; } = new();
}

/// <summary>Eine Abhängigkeit: Name + Version der referenzierten Bibliothek.</summary>
public sealed class DependencyRef
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
}
