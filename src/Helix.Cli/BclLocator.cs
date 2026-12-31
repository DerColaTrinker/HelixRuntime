using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// Sucht die Basisklassenbibliothek (core.lib.hxa).
///
/// Erwartetes SDK-Layout (siehe publish.sh):
///   publish/&lt;rid&gt;/helix
///   publish/&lt;rid&gt;/libs/core.lib.hxa
///
/// Reihenfolge der Suchorte (jeweils zuerst im libs/-Unterordner, dann direkt):
///   1. Explizite Angabe (--bcl, Pfad wie angegeben)
///   2. Umgebungsvariable HELIX_BCL
///   3. Verzeichnis des helix-Programms (SDK-Fall)
///   4. Verzeichnis der Anwendung (mitgeführte Kopie)
///   5. Aktuelles Verzeichnis
/// </summary>
public static class BclLocator
{
    public static string? Find(string? explicitPath, string? appDirectory)
    {
        if (!string.IsNullOrEmpty(explicitPath) && File.Exists(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var baseDirectories = new List<string?>();

        // HELIX_BCL darf direkt auf die Datei ODER auf einen Ordner zeigen.
        string? env = Environment.GetEnvironmentVariable("HELIX_BCL");
        if (!string.IsNullOrEmpty(env))
        {
            if (File.Exists(env)) return Path.GetFullPath(env);
            if (Directory.Exists(env)) baseDirectories.Add(env);
        }

        baseDirectories.Add(AppContext.BaseDirectory);
        if (appDirectory != null) baseDirectories.Add(appDirectory);
        baseDirectories.Add(Directory.GetCurrentDirectory());

        foreach (var baseDir in baseDirectories)
        {
            if (baseDir == null) continue;

            // SDK-Layout: libs/core.lib.hxa
            string inLibs = Path.Combine(baseDir, HelixFormat.SdkLibsFolder, HelixFormat.CoreLibFileName);
            if (File.Exists(inLibs)) return Path.GetFullPath(inLibs);

            // Fallback: direkt daneben (ältere Layouts, manuelle Installationen).
            string direct = Path.Combine(baseDir, HelixFormat.CoreLibFileName);
            if (File.Exists(direct)) return Path.GetFullPath(direct);
        }

        // Am Ende noch einmal die Umgebungsvariable als direkter Dateipfad.
        if (!string.IsNullOrEmpty(env) && File.Exists(env)) return Path.GetFullPath(env);
        return null;
    }
}
