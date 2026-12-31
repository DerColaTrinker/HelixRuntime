using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Der Compiler-Treiber orchestriert die komplette Pipeline:
///
///   Quelldateien laden -> parsen -> binden -> emittieren -> Archiv schreiben
///
/// Bei Fehlern in einer Phase wird abgebrochen und das Ergebnis enthält alle
/// bisher gefundenen Diagnosen.
/// </summary>
public static class CompilerDriver
{
    public static CompilerResult Compile(CompilerOptions options)
    {
        var diagnostics = new DiagnosticBag();

        // 1) Quelltexte laden und parsen.
        string baseDirectory = options.BaseDirectory ?? Directory.GetCurrentDirectory();
        var units = new List<CompilationUnitSyntax>();
        var sources = new List<SourceText>();
        foreach (string path in options.SourceFiles)
        {
            string fullPath = Path.IsPathRooted(path) ? path : Path.Combine(baseDirectory, path);
            if (!File.Exists(fullPath))
            {
                diagnostics.Add(DiagnosticSeverity.Error, "HX0001",
                    $"Die Quelldatei '{path}' wurde nicht gefunden.", new SourceSpan(path, 0, 0));
                continue;
            }
            var source = new SourceText(path.Replace('\\', '/'), File.ReadAllText(fullPath));
            sources.Add(source);
            units.Add(new HelixParser(source, diagnostics).ParseCompilationUnit());
        }
        if (diagnostics.HasErrors)
        {
            return new CompilerResult { Success = false, Diagnostics = diagnostics, SourceTexts = sources };
        }

        // 2) Referenz-Archive öffnen (für die Typen der Bibliotheken).
        var references = new List<ArchiveReader>();
        foreach (string refPath in options.ReferencePaths)
        {
            if (!File.Exists(refPath))
            {
                diagnostics.Add(DiagnosticSeverity.Error, "HX0002",
                    $"Die referenzierte Bibliothek '{refPath}' wurde nicht gefunden.", new SourceSpan(refPath, 0, 0));
                continue;
            }
            try
            {
                references.Add(new ArchiveReader(refPath));
            }
            catch (Exception ex)
            {
                diagnostics.Add(DiagnosticSeverity.Error, "HX0003",
                    $"Bibliothek '{refPath}' konnte nicht geöffnet werden: {ex.Message}", new SourceSpan(refPath, 0, 0));
            }
        }
        if (diagnostics.HasErrors)
        {
            return new CompilerResult { Success = false, Diagnostics = diagnostics, SourceTexts = sources };
        }

        // 3) Binden (semantische Analyse).
        var binder = new HelixBinder(units, references, diagnostics, options.TestMode);
        binder.Bind();
        if (diagnostics.HasErrors)
        {
            return new CompilerResult { Success = false, Diagnostics = diagnostics, SourceTexts = sources };
        }

        // 4) Für Anwendungen: Einstiegspunkt prüfen.
        string? entryPoint = null;
        if (!options.AsLibrary)
        {
            if (binder.EntryPoint is null)
            {
                diagnostics.Add(DiagnosticSeverity.Error, "HX2045",
                    "Kein Einstiegspunkt gefunden: Es muss eine statische Main-Methode geben.", SourceSpan.None);
                return new CompilerResult { Success = false, Diagnostics = diagnostics };
            }
            entryPoint = binder.EntryPoint.Owner.FullName + "::" + binder.EntryPoint.Name;
        }

        // 5) Emittieren (eine Typdefinition pro Klasse).
        var emitter = new HelixEmitter(binder);
        var archive = new ArchiveWriter(new ArchiveManifest
        {
            Name = options.ArchiveName,
            Kind = options.AsLibrary ? ArchiveKind.Library : ArchiveKind.Application,
            EntryPoint = entryPoint,
            Compiler = "Helix " + HelixFormat.ToolVersion,
            IncludeSource = options.IncludeSource,
        });

        foreach (var type in binder.InternalTypes)
        {
            archive.AddType(emitter.EmitType(type));
        }
        // Generische Instanzen werden NICHT emittiert: Die Laufzeit baut sie
        // bei Bedarf aus der Definition im Archiv (ResolveRuntimeGeneric) —
        // emittierte Instanzen würden die Typauflösung in referenzierenden
        // Archiven nur verwirren (Doppelnamen mit/ohne Typparameter).

        // 6) Quelltexte mit ins Archiv (für Debugger und Anzeige).
        if (options.IncludeSource)
        {
            foreach (var source in sources)
            {
                archive.AddSource(HelixFormat.SourceFolder + source.Path, source.Text);
            }
        }

        // 6b) Referenzierte Bibliotheken einbetten (--embed, Fat-Archiv).
        foreach (string libPath in options.EmbeddedLibPaths)
        {
            if (!File.Exists(libPath)) continue;
            string libName;
            using (var libReader = new ArchiveReader(libPath))
            {
                libName = string.IsNullOrEmpty(libReader.Manifest.Name)
                    ? Path.GetFileNameWithoutExtension(libPath)
                    : libReader.Manifest.Name;
            }
            archive.AddEmbeddedLib(libName, File.ReadAllBytes(libPath));
        }

        // 6c) Abhängigkeiten: alle referenzierten Bibliotheken (außer der BCL
        //     und der selbst gebauten) als Dependencies im Manifest aufnehmen.
        foreach (string refPath in options.ReferencePaths)
        {
            if (!File.Exists(refPath)) continue;
            try
            {
                using var refReader = new ArchiveReader(refPath);
                if (refReader.Manifest.Kind != ArchiveKind.Library) continue;
                if (refReader.Manifest.Name == HelixFormat.CoreLibName) continue; // BCL
                if (!archive.HasDependency(refReader.Manifest.Name))
                {
                    archive.AddDependency(refReader.Manifest.Name, refReader.Manifest.Version);
                }
            }
            catch { /* Beschädigte Refs ignorieren */ }
        }

        // 7) Archiv schreiben.
        string outputPath = options.OutputPath.Replace('\\', '/');
        string? outputDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDir)) Directory.CreateDirectory(outputDir);
        archive.WriteToFile(outputPath);

        return new CompilerResult
        {
            Success = true,
            Diagnostics = diagnostics,
            OutputPath = outputPath,
            TypeCount = binder.InternalTypes.Count,
            SourceTexts = sources,
        };
    }
}
