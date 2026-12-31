namespace Helix.Common;

/// <summary>
/// Hilfsklasse zum Schreiben/Lesen von String-Tabellen in .hxt-Dateien.
/// String-Tabellen deduplizieren: Jeder String erscheint nur einmal, die
/// Instruktionen (LdcStr, CallIntr) verweisen über einen Index darauf.
/// </summary>
public static class StringTable
{
    /// <summary>Schreibt die Liste der Strings (mit 7-Bit-Längenpräfix) in den Writer.</summary>
    public static void Write(BinaryWriter writer, IReadOnlyList<string> strings)
    {
        writer.Write(strings.Count);
        foreach (string s in strings)
        {
            writer.Write(s);
        }
    }

    /// <summary>Liest eine String-Tabelle, die mit Write geschrieben wurde.</summary>
    public static List<string> Read(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        var list = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            list.Add(reader.ReadString());
        }
        return list;
    }
}
