namespace Helix.Compiler;

/// <summary>
/// Art eines eingebauten Members. In Version 1 bleibt nur der Array-Length-
/// Sonderfall übrig: Arrays sind keine Klassen, daher kann "arr.Length"
/// nicht über eine Brückenklasse gebunden werden. Alle anderen eingebauten
/// Member (Strings, int) laufen über die Brückenklassen der BCL
/// (System.String, System.Int32) – dort sind sie ganz normale Member.
/// </summary>
public enum BuiltinMemberKind
{
    /// <summary>"Length" eines Arrays -> eigener Opcode LdLen.</summary>
    ArrayLength,
}
