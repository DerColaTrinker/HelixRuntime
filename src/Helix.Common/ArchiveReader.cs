using System.IO.Compression;

namespace Helix.Common;

/// <summary>
/// Öffnet ein .hxa-Archiv im Lesezugriff und erlaubt:
///  - das Auflisten aller enthaltenen Klassen,
///  - das (lazy) Laden einzelner Typdefinitionen,
///  - das Lesen eingebetteter Quelltexte und Bibliotheken.
///
/// Die Runtime hält mehrere Archive gleichzeitig (Anwendung + Bibliotheken +
/// BCL) in einem "Archiv-Set" und löst Typen namensbasiert darüber auf.
/// </summary>
public sealed class ArchiveReader : IDisposable
{
    private readonly ZipArchive _zip;
    private readonly string _pathOrName;

    /// <summary>Das gelesene Manifest.</summary>
    public ArchiveManifest Manifest { get; }

    /// <summary>Erzeugt einen Reader für eine Archivdatei auf der Festplatte.</summary>
    public ArchiveReader(string path)
    {
        _pathOrName = path;
        var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        _zip = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false);
        Manifest = ReadManifest();
    }

    /// <summary>Erzeugt einen Reader für Archiv-Bytes (z. B. eingebettete Bibliothek).</summary>
    public ArchiveReader(byte[] data, string displayName)
    {
        _pathOrName = displayName;
        var ms = new MemoryStream(data);
        _zip = new ZipArchive(ms, ZipArchiveMode.Read, leaveOpen: false);
        Manifest = ReadManifest();
    }

    private ArchiveManifest ReadManifest()
    {
        var entry = _zip.GetEntry(HelixFormat.ManifestEntry)
            ?? throw new InvalidDataException($"Archiv '{_pathOrName}' enthält kein manifest.json.");
        using var reader = new StreamReader(entry.Open());
        var manifest = ManifestJson.Parse(reader.ReadToEnd());

        // Formatversion prüfen: Zu neue Archive braucht eine neuere Toolchain,
        // zu alte müssen neu gebaut werden. Beides klar melden statt still zu brechen.
        if (manifest.FormatVersion != HelixFormat.FormatVersion)
        {
            string hinweis = manifest.FormatVersion > HelixFormat.FormatVersion
                ? "ist neuer als die unterstützte Version – bitte helix aktualisieren"
                : "ist älter als die unterstützte Version – bitte das Archiv neu bauen (helix build)";
            throw new InvalidDataException(
                $"Das Archiv '{_pathOrName}' hat Formatversion {manifest.FormatVersion} und {hinweis} (unterstützt: {HelixFormat.FormatVersion}).");
        }

        return manifest;
    }

    /// <summary>Alle im Archiv enthaltenen Typnamen (aus den .hxt-Einträgen).</summary>
    public IReadOnlyList<string> TypeNames
    {
        get
        {
            var names = new List<string>();
            foreach (var entry in _zip.Entries)
            {
                if (entry.FullName.StartsWith(HelixFormat.ClassesFolder, StringComparison.Ordinal)
                    && entry.FullName.EndsWith(".hxt", StringComparison.Ordinal))
                {
                    names.Add(entry.FullName[HelixFormat.ClassesFolder.Length..^4]);
                }
            }
            names.Sort(StringComparer.Ordinal);
            return names;
        }
    }

    /// <summary>Lädt die Definition eines Typs; null, wenn das Archiv ihn nicht enthält.</summary>
    public TypeDefinition? TryReadType(string fullName)
    {
        var entry = _zip.GetEntry(HelixFormat.ClassesFolder + fullName + ".hxt");
        if (entry is null) return null;
        using var stream = entry.Open();
        return TypeFileReader.Read(stream);
    }

    /// <summary>Liest eine eingebettete Quelldatei (z. B. "src/Main.hx"); null wenn nicht vorhanden.</summary>
    public string? TryReadSource(string archiveRelativePath)
    {
        var entry = _zip.GetEntry(archiveRelativePath);
        if (entry is null) return null;
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    /// <summary>Alle eingebetteten Bibliotheken (Name laut Eintragspfad).</summary>
    public IReadOnlyList<EmbeddedLibEntry> EmbeddedLibs
    {
        get
        {
            var libs = new List<EmbeddedLibEntry>();
            foreach (var entry in _zip.Entries)
            {
                if (entry.FullName.StartsWith(HelixFormat.LibsFolder, StringComparison.Ordinal)
                    && entry.FullName.EndsWith(HelixFormat.LibExtension, StringComparison.Ordinal))
                {
                    string fileName = entry.FullName[HelixFormat.LibsFolder.Length..];
                    string name = fileName[..^HelixFormat.LibExtension.Length];
                    using var ms = new MemoryStream();
                    using (var s = entry.Open()) { s.CopyTo(ms); }
                    libs.Add(new EmbeddedLibEntry { Name = name, Data = ms.ToArray() });
                }
            }
            return libs;
        }
    }

    /// <summary>Anzeigename des Archivs (Pfad oder eingebetteter Name).</summary>
    public string DisplayName => _pathOrName;

    /// <summary>
    /// Bytecode-Verifikation: alle Typen des Archivs auf Strukturfehler
    /// prüfen (unbekannte Opcodes, Referenz-Indizes außerhalb der Tabellen,
    /// Sprungziele/Exception-Bereiche außerhalb des Codes).
    /// </summary>
    public List<string> VerifyAll()
    {
        var errors = new List<string>();
        foreach (string typeName in TypeNames)
        {
            var def = TryReadType(typeName);
            if (def is null) continue;
            foreach (string message in BytecodeVerifier.Verify(def))
            {
                errors.Add($"[{DisplayName}] {message}");
            }
        }
        return errors;
    }

    public void Dispose() => _zip.Dispose();
}
