namespace Helix.Common;

/// <summary>
/// Art eines Helix-Archivs:
/// Application = ausführbare Anwendung mit Entry-Point (Main),
/// Library = Bibliothek ohne Entry-Point (Dateiname *.lib.hxa).
/// </summary>
public enum ArchiveKind
{
    Application,
    Library,
}
