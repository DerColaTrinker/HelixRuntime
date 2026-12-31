using Helix.Common;

namespace Helix.Cli;

/// <summary>
/// Sucht die Basisklassenbibliothek (Helix.Bcl.lib.hxa).
/// Reihenfolge: explizite Angabe → Umgebungsvariable HELIX_BCL →
/// Verzeichnis des helix-Programms → Verzeichnis der Anwendung → aktuelles Verzeichnis.
/// </summary>
public static class BclLocator
{
    public static string? Find(string? explicitPath, string? appDirectory)
    {
        var candidates = new List<string?>();

        if (!string.IsNullOrEmpty(explicitPath)) candidates.Add(explicitPath);

        string? env = Environment.GetEnvironmentVariable("HELIX_BCL");
        if (!string.IsNullOrEmpty(env)) candidates.Add(env);

        candidates.Add(Path.Combine(AppContext.BaseDirectory, HelixFormat.BclFileName));
        if (appDirectory != null) candidates.Add(Path.Combine(appDirectory, HelixFormat.BclFileName));
        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), HelixFormat.BclFileName));

        foreach (var candidate in candidates)
        {
            if (candidate != null && File.Exists(candidate)) return Path.GetFullPath(candidate);
        }
        return null;
    }
}
