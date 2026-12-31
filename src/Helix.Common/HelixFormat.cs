namespace Helix.Common;

/// <summary>
/// Feste Konstanten des Helix-Dateiformats.
/// Hier ist alles an einem Ort, damit Compiler und Runtime garantiert
/// dieselben Werte verwenden.
/// </summary>
public static class HelixFormat
{
    /// <summary>Magische Bytes am Anfang einer .hxt-Typdatei ("HXT1").</summary>
    public static readonly byte[] TypeFileMagic = { (byte)'H', (byte)'X', (byte)'T', (byte)'1' };

    /// <summary>Aktuelle Version des Archivformats.</summary>
    public const int FormatVersion = 3;

    /// <summary>Dateiendung eines Helix-Archivs (Anwendung).</summary>
    public const string AppExtension = ".hxa";

    /// <summary>Dateiendung eines Helix-Archivs (Bibliothek).</summary>
    public const string LibExtension = ".lib.hxa";

    /// <summary>Dateiendung von HCS-Quellcode.</summary>
    public const string SourceExtension = ".hx";

    /// <summary>Name des Manifest-Eintrags im Archiv.</summary>
    public const string ManifestEntry = "manifest.json";

    /// <summary>Ordner für Typdateien innerhalb des Archivs.</summary>
    public const string ClassesFolder = "classes/";

    /// <summary>Ordner für eingebettete Bibliotheken innerhalb des Archivs.</summary>
    public const string LibsFolder = "libs/";

    /// <summary>
    /// Ordner für SDK-Bibliotheken neben dem helix-Programm
    /// (publish/&lt;rid&gt;/libs/). Die Runtime sucht die Basisklassenbibliothek hier.
    /// </summary>
    public const string SdkLibsFolder = "libs";

    /// <summary>Ordner für Quelltexte innerhalb des Archivs.</summary>
    public const string SourceFolder = "src/";

    /// <summary>
    /// Dateiname der Basisklassenbibliothek ("core") im SDK-lib/-Ordner.
    /// </summary>
    public const string CoreLibFileName = "core.lib.hxa";

    /// <summary>Name der Basisklassenbibliothek im Manifest.</summary>
    public const string CoreLibName = "core";

    /// <summary>Versionsangabe der Toolchain (für Manifest und CLI).</summary>
    public const string ToolVersion = "0.1.0";
}
