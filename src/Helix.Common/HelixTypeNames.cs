namespace Helix.Common;

/// <summary>
/// Hilfsfunktionen für Typverweise.
///
/// Ein Typverweis ist ein einfacher String:
///   "int", "bool", "string", "object", "void"  -> Primitive
///   "Mein.Namespace.Klasse"                    -> Klasse (voll qualifiziert)
///   "int[]" oder "Mein.Namespace.Klasse[]"     -> 1-dimensionales Array
/// Der Compiler erzeugt diese Namen, die Runtime löst sie über das
/// Archiv-Set (alle geladenen Archive) auf.
/// </summary>
public static class HelixTypeNames
{
    public const string Int = "int";
    public const string Double = "double";
    public const string Char = "char";
    public const string Bool = "bool";
    public const string String = "string";
    public const string Object = "object";
    public const string Void = "void";

    /// <summary>Ist der Verweis einer der eingebauten Primitiv-Typen?</summary>
    public static bool IsPrimitive(string typeRef)
        => typeRef is Int or Double or Char or Bool or String or Object or Void;

    /// <summary>Ist der Verweis ein Array-Typ ("...[]")?</summary>
    public static bool IsArray(string typeRef)
        => typeRef.EndsWith("[]", StringComparison.Ordinal);

    /// <summary>Liefert bei einem Array-Typ den Elementtyp, sonst null.</summary>
    public static string? ArrayElementType(string typeRef)
        => IsArray(typeRef) ? typeRef[..^2] : null;

    /// <summary>Baut den Array-Typverweis für einen Elementtyp.</summary>
    public static string MakeArray(string elementTypeRef) => elementTypeRef + "[]";

    /// <summary>
    /// Kann ein Wert des Quell-Typs implizit dem Ziel-Typ zugewiesen werden?
    /// (Regeln des Compilers: Identität, int/bool/string -> object,
    /// Unterklasse -> Oberklasse. Null-Prüfungen macht der Binder separat.)
    /// </summary>
    public static bool IsImplicitlyConvertible(string from, string to)
    {
        if (from == to) return true;
        if (to == Object && (from == Int || from == Bool || from == String || IsArray(from) || (!IsPrimitive(from) && !IsArray(from))))
            return true;
        return false;
    }
}
