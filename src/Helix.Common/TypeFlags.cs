using System.Text.Json.Serialization;

namespace Helix.Common;

/// <summary>
/// Flags für Klassendeklarationen. Werden im Compiler geprüft und 1:1 in
/// die .hxt-Typdatei serialisiert (als u16).
/// </summary>
[Flags]
public enum TypeFlags : ushort
{
    None = 0,
    /// <summary>public – von außen sichtbar.</summary>
    Public = 1,
    /// <summary>internal – nur innerhalb desselben Archivs sichtbar (Standard).</summary>
    Internal = 2,
    /// <summary>abstract – kann nicht instanziiert werden, darf abstrakte Member haben.</summary>
    Abstract = 4,
    /// <summary>sealed – kann nicht als Basisklasse dienen.</summary>
    Sealed = 8,
    /// <summary>static – enthält nur statische Member (z. B. System.Console).</summary>
    Static = 16,

    /// <summary>enum – benannte int-Konstanten (die Werte sind zur Laufzeit ints).</summary>
    Enum = 32,

    /// <summary>interface – nur Methoden-/Property-Signaturen.</summary>
    Interface = 64,

    /// <summary>struct – Wertetyp mit unveränderlichen Membern (immutable-by-default).</summary>
    Struct = 128,

    /// <summary>delegate – Methodensignatur als Typ (Callback-Typ).</summary>
    Delegate = 256,

    /// <summary>test – Klasse, deren Methoden automatisch Unit-Tests sind.</summary>
    Test = 512,

    /// <summary>
    /// extension – Erweiterungsklasse: öffentliche Methoden sind
    /// Erweiterungsmethoden auf dem Empfänger-Typ (Klassenkopf-Parameter).
    /// </summary>
    Extension = 1024,
}

/// <summary>
/// Flags für Member (Felder, Methoden, Properties). 1:1 in .hxt serialisiert.
/// </summary>
[Flags]
public enum MemberFlags : ushort
{
    None = 0,
    Public = 1,
    Private = 2,
    Protected = 4,
    Internal = 8,
    Static = 16,
    Virtual = 32,
    Abstract = 64,
    Override = 128,
    Sealed = 256,
    ReadOnly = 512,
    Const = 1024,
    Extern = 2048,

    /// <summary>params – letzter Parameter ist ein Variablen-Array.</summary>
    Params = 4096,

    /// <summary>test – Unit-Test-Methode (wird im Normal-Build aus dem Archiv entfernt).</summary>
    Test = 8192,
}

/// <summary>
/// Erweiterungsmethoden für die Flags-Enums (z. B. für Fehlermeldungen).
/// </summary>
public static class FlagExtensions
{
    /// <summary>Menschlich lesbarer Zugriffsmodifikator eines Members.</summary>
    public static string AccessName(this MemberFlags flags) => flags switch
    {
        MemberFlags.Public => "public",
        MemberFlags.Private => "private",
        MemberFlags.Protected => "protected",
        MemberFlags.Internal => "internal",
        _ => "internal",
    };
}
