namespace Helix.Common;

/// <summary>
/// Eine Methoden-Referenz: Auf welche Methode eines (ggf. fremden) Typs
/// verweist eine Instruktion wie Call/CallVirt/NewObj?
/// Gespeichert als Indizes in die Typverweis-Tabelle der .hxt-Datei.
/// Die Runtime löst das beim Laden in eine konkrete RuntimeMethode auf.
/// </summary>
public sealed class MethodRefEntry
{
    /// <summary>Index des Typverweises, an dem die Methode deklariert ist.</summary>
    public int TypeRefIndex { get; set; }

    /// <summary>Name der Methode (Konstruktoren heißen ".ctor").</summary>
    public string Name { get; set; } = "";

    /// <summary>Indizes der Parametertyp-Verweise (für Überladungs-Auflösung).</summary>
    public int[] ParamTypeRefIndices { get; set; } = Array.Empty<int>();
}
