using System.IO.Compression;

namespace Helix.Common;

/// <summary>
/// Ein Eintrag für eine eingebettete Bibliothek (nur relevant bei --embed).
/// </summary>
public sealed class EmbeddedLibEntry
{
    /// <summary>Name der Bibliothek (aus ihrem Manifest, z. B. "MeineLib").</summary>
    public string Name { get; set; } = "";

    /// <summary>Die vollständigen Bytes des eingebetteten .lib.hxa-Archivs.</summary>
    public byte[] Data { get; set; } = Array.Empty<byte>();
}

/// <summary>
/// Ein Quelldatei-Eintrag im Archiv (Relativpfad + Text).
/// </summary>
public sealed class SourceEntry
{
    /// <summary>Relativer Pfad innerhalb des Archivs, z. B. "src/Main.hx".</summary>
    public string Path { get; set; } = "";

    /// <summary>Inhalt der Quelldatei.</summary>
    public string Text { get; set; } = "";
}

/// <summary>
/// Schreibt ein vollständiges Helix-Archiv (.hxa): manifest.json, eine
/// .hxt-Typdatei pro Klasse, optional Quelltexte und eingebettete Bibliotheken.
/// </summary>
public sealed class ArchiveWriter
{
    private readonly ArchiveManifest _manifest;
    private readonly List<TypeDefinition> _types = new();
    private readonly List<SourceEntry> _sources = new();
    private readonly List<EmbeddedLibEntry> _embeddedLibs = new();

    public ArchiveWriter(ArchiveManifest manifest)
    {
        _manifest = manifest;
    }

    /// <summary>Fügt eine Klasse zum Archiv hinzu.</summary>
    public void AddType(TypeDefinition type) => _types.Add(type);

    /// <summary>Fügt eine Quelldatei hinzu (für den Debugger, optional).</summary>
    public void AddSource(string archiveRelativePath, string text)
        => _sources.Add(new SourceEntry { Path = archiveRelativePath, Text = text });

    /// <summary>Bettet eine referenzierte Bibliothek ein (--embed).</summary>
    public void AddEmbeddedLib(string name, byte[] data)
        => _embeddedLibs.Add(new EmbeddedLibEntry { Name = name, Data = data });

    /// <summary>Registriert eine Abhängigkeit (Name + Version) im Manifest.</summary>
    public void AddDependency(string name, string version)
    {
        _manifest.Dependencies.Add(new DependencyRef { Name = name, Version = version });
    }

    /// <summary>Hat diese Abhängigkeit bereits?</summary>
    public bool HasDependency(string name)
        => _manifest.Dependencies.Any(d => d.Name == name);

    /// <summary>Baut das Archiv und schreibt es in den Stream.</summary>
    public void WriteTo(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);

        // 1) Manifest
        var manifestEntry = zip.CreateEntry(HelixFormat.ManifestEntry, CompressionLevel.Fastest);
        using (var w = new StreamWriter(manifestEntry.Open()))
        {
            w.Write(ManifestJson.Write(_manifest));
        }

        // 2) Eine Typdatei pro Klasse – Name = voll qualifizierter Klassenname.
        foreach (var type in _types)
        {
            var entry = zip.CreateEntry(HelixFormat.ClassesFolder + type.FullName + ".hxt", CompressionLevel.Fastest);
            using (var s = entry.Open())
            {
                TypeFileWriter.Write(type, s);
            }
        }

        // 3) Quelltexte (für Debugger und Anzeige)
        foreach (var src in _sources)
        {
            var entry = zip.CreateEntry(src.Path, CompressionLevel.Fastest);
            using var w = new StreamWriter(entry.Open());
            w.Write(src.Text);
        }

        // 4) Eingebettete Bibliotheken
        foreach (var lib in _embeddedLibs)
        {
            var entry = zip.CreateEntry(HelixFormat.LibsFolder + lib.Name + HelixFormat.LibExtension, CompressionLevel.Fastest);
            using var s = entry.Open();
            s.Write(lib.Data, 0, lib.Data.Length);
        }
    }

    /// <summary>Baut das Archiv und schreibt es in eine Datei.</summary>
    public void WriteToFile(string path)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        WriteTo(fs);
    }
}
