using Helix.Common;
using Helix.Compiler;
using Helix.Runtime;

namespace Helix.Tests;

/// <summary>
/// Hilfsklasse für die Tests: kompiliert HCS-Quelltext in-memory zu Archiven,
/// legt Referenzen als Temp-Dateien ab und führt Archive in einer VM mit
/// umgeleiteter Ausgabe aus.
/// </summary>
public static class TestHost
{
    private static byte[]? _bclBytes;
    private static string _tempDir = null!;

    /// <summary>Finde das Repository-Root (Ordner, der "bcl" enthält).</summary>
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "bcl"))) return dir.FullName;
            dir = dir.Parent!;
        }
        throw new InvalidOperationException("Repository-Root (mit bcl/) nicht gefunden.");
    }

    /// <summary>Das Repository-Root (für Tests, die Projektordner brauchen).</summary>
    public static string RepoRoot => FindRepoRoot();

    /// <summary>
    /// Schreibt die kompilierte BCL in eine Temp-Datei und liefert den Pfad
    /// (für CLI-Aufrufe mit --bcl).
    /// </summary>
    public static string WriteBclFile()
    {
        return WriteTemp("bcl-ref-" + Guid.NewGuid().ToString("N") + HelixFormat.LibExtension, BuildBcl());
    }

    /// <summary>Kompiliert die Basisklassenbibliothek einmalig (Bootstrapping).</summary>
    public static byte[] BuildBcl()
    {
        if (_bclBytes != null) return _bclBytes;

        string root = FindRepoRoot();
        string bclDir = Path.Combine(root, "bcl");
        var sources = Directory.EnumerateFiles(bclDir, "*.hx", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(bclDir, f).Replace('\\', '/'))
            .Where(p => !p.StartsWith("Tests/", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        string outputPath = EnsureTempDir("bcl");
        var result = CompilerDriver.Compile(new CompilerOptions
        {
            SourceFiles = sources,
            AsLibrary = true,
            ArchiveName = HelixFormat.CoreLibName,
            OutputPath = outputPath,
            IncludeSource = false,
            BaseDirectory = bclDir,
        });

        if (!result.Success)
        {
            throw new InvalidOperationException(
                "Die Basisklassenbibliothek konnte nicht kompiliert werden:\n" +
                string.Join("\n", result.Diagnostics.FormatAll()));
        }
        _bclBytes = File.ReadAllBytes(outputPath);
        return _bclBytes;
    }

    /// <summary>Kompiliert einen HCS-Quelltext (BCL wird immer referenziert).</summary>
    public static (bool Success, DiagnosticBag Diagnostics, byte[]? Archive) Compile(
        string source, bool asLibrary = false, string sourcePath = "src/Main.hx", bool testMode = false)
    {
        // Quelltext nach <Temp>/src/Main.hx schreiben (BaseDirectory = Temp-Verzeichnis).
        WriteSource(source);
        string bclFile = WriteTemp("bcl-" + Guid.NewGuid().ToString("N") + HelixFormat.LibExtension, BuildBcl());
        var options = new CompilerOptions
        {
            SourceFiles = { sourcePath },
            ReferencePaths = { bclFile },
            AsLibrary = asLibrary,
            ArchiveName = "TestApp",
            OutputPath = EnsureTempDir("app-" + Guid.NewGuid().ToString("N") + (asLibrary ? HelixFormat.LibExtension : HelixFormat.AppExtension)),
            IncludeSource = true,
            BaseDirectory = _tempDir,
            TestMode = testMode,
        };
        var result = CompilerDriver.Compile(options);
        return (result.Success, result.Diagnostics, result.Success ? File.ReadAllBytes(options.OutputPath) : null);
    }

    /// <summary>Kompiliert einen Quelltext mit zusätzlichen Bibliotheken (als Bytes).</summary>
    public static (bool Success, DiagnosticBag Diagnostics, byte[]? Archive) CompileWithLibs(
        string source, params byte[][] libs)
    {
        WriteSource(source);
        string bclFile = WriteTemp("bcl-" + Guid.NewGuid().ToString("N") + HelixFormat.LibExtension, BuildBcl());
        var refs = new List<string> { bclFile };
        foreach (var lib in libs)
        {
            refs.Add(WriteTemp("lib-" + Guid.NewGuid().ToString("N") + HelixFormat.LibExtension, lib));
        }
        var options = new CompilerOptions
        {
            SourceFiles = { "src/Main.hx" },
            ReferencePaths = refs,
            ArchiveName = "TestApp",
            OutputPath = EnsureTempDir("app-" + Guid.NewGuid().ToString("N") + HelixFormat.AppExtension),
            IncludeSource = true,
            BaseDirectory = _tempDir,
        };
        var result = CompilerDriver.Compile(options);
        return (result.Success, result.Diagnostics, result.Success ? File.ReadAllBytes(options.OutputPath) : null);
    }

    /// <summary>Führt ein Anwendungsarchiv aus und fängt die Ausgaben ab.</summary>
    public static (int ExitCode, string Out, string Err) Run(byte[] appBytes, string[]? args = null, params byte[][] libs)
    {
        var app = new ArchiveReader(appBytes, "app");
        var opened = new List<IDisposable> { app };
        // Die BCL gehört immer dazu (so wie bei der CLI auch).
        var bcl = new ArchiveReader(BuildBcl(), "bcl");
        opened.Add(bcl);
        var readers = new List<ArchiveReader> { app, bcl };
        foreach (var lib in libs)
        {
            var reader = new ArchiveReader(lib, "lib");
            opened.Add(reader);
            readers.Add(reader);
        }

        try
        {
            var set = ArchiveSet.Create(readers);
            if (set.Errors.Count > 0)
            {
                throw new InvalidOperationException("Archiv-Set-Fehler: " + string.Join("; ", set.Errors));
            }
            var vm = new VirtualMachine(set)
            {
                Out = new StringWriter(),
                Error = new StringWriter(),
            };
            var result = vm.RunProgram(app, args ?? Array.Empty<string>());
            string stdout = ((StringWriter)vm.Out).ToString()!.Replace("\r\n", "\n");
            string stderr = ((StringWriter)vm.Error).ToString()!.Replace("\r\n", "\n");
            return (result.ExitCode, stdout, stderr);
        }
        finally
        {
            foreach (var disposable in opened) disposable.Dispose();
        }
    }

    /// <summary>Schreibt den Test-Quelltext nach <Temp>/src/Main.hx (Konvention).</summary>
    private static string WriteSource(string source)
    {
        if (_tempDir == null)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "helix-tests-" + Guid.NewGuid().ToString("N"));
        }
        string srcDir = Path.Combine(_tempDir, "src");
        Directory.CreateDirectory(srcDir);
        string path = Path.Combine(srcDir, "Main.hx");
        File.WriteAllText(path, source);
        return path;
    }

    private static string EnsureTempDir(string fileName)
    {
        if (_tempDir == null)
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "helix-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }
        string path = Path.Combine(_tempDir, fileName);
        return path;
    }

    private static string WriteTemp(string fileName, byte[] data)
    {
        string path = EnsureTempDir(fileName);
        File.WriteAllBytes(path, data);
        return path;
    }
}
