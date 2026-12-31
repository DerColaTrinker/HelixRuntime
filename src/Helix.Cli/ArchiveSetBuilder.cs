using Helix.Common;
using Helix.Runtime;

namespace Helix.Cli;

/// <summary>
/// Baut das Archiv-Set für run/debug:
///   1. Anwendung
///   2. eingebettete Bibliotheken (aus dem Archiv)
///   3. externe Bibliotheken (libs/ neben der Anwendung) – überschreiben
///      eingebettete Kopien gleichen Namens (Hotfix ohne Rebuild)
///   4. BCL (immer zuletzt, wird nie eingebettet)
/// </summary>
public static class ArchiveSetBuilder
{
    /// <summary>
    /// Baut das Set. Gibt null zurück, wenn Fehler auftraten (stehen in "errors").
    /// Alle geöffneten Reader stehen in "opened" und müssen disposed werden.
    /// </summary>
    public static ArchiveSet? Build(ArchiveReader app, string? bclPath, List<string> errors, List<IDisposable> opened)
    {
        opened.Add(app);

        // Bibliotheken nach Name sammeln: eingebettet zuerst, extern überschreibt.
        var libsByName = new Dictionary<string, ArchiveReader>(StringComparer.OrdinalIgnoreCase);
        var readersInOrder = new List<ArchiveReader> { app };

        foreach (var embedded in app.EmbeddedLibs)
        {
            var reader = new ArchiveReader(embedded.Data, "eingebettet:" + embedded.Name);
            opened.Add(reader);
            libsByName[embedded.Name] = reader;
        }

        string appDirectory = Path.GetDirectoryName(Path.GetFullPath(app.DisplayName)) ?? ".";
        string libsDir = Path.Combine(appDirectory, "libs");
        if (Directory.Exists(libsDir))
        {
            foreach (string libFile in Directory.EnumerateFiles(libsDir, "*" + HelixFormat.LibExtension))
            {
                var reader = new ArchiveReader(libFile);
                opened.Add(reader);
                string name = reader.Manifest.Name;
                if (libsByName.TryGetValue(name, out var embeddedCopy))
                {
                    // Externe Kopie gewinnt (siehe PLAN.md: Hotfix-Verhalten).
                    opened.Remove(embeddedCopy);
                    readersInOrder.Remove(embeddedCopy);
                    embeddedCopy.Dispose();
                }
                libsByName[name] = reader;
            }
        }

        foreach (var lib in libsByName.Values)
        {
            if (!readersInOrder.Contains(lib)) readersInOrder.Add(lib);
        }

        // BCL ans Ende (Typen der Anwendung dürfen Standardtypen "überdecken",
        // Konflikte meldet ArchiveSet.Create aber als Fehler).
        if (bclPath != null)
        {
            var bcl = new ArchiveReader(bclPath);
            opened.Add(bcl);
            readersInOrder.Add(bcl);
        }
        else
        {
            errors.Add("Basisklassenbibliothek (Helix.Bcl.lib.hxa) wurde nicht gefunden – bitte publish.sh/publish.cmd ausführen oder --bcl angeben.");
        }

        var set = ArchiveSet.Create(readersInOrder);
        errors.AddRange(set.Errors);
        return set.Errors.Count > 0 ? null : set;
    }
}
