namespace Helix.Runtime;

/// <summary>
/// Basisklasse aller Helix-Heap-Objekte. Nur das Mark-Bit für den
/// Garbage Collector ist hier verankert; die konkreten Sorten sind
/// <see cref="HelixInstance"/> (Klasseninstanz) und <see cref="HelixArray"/>.
///
/// Hinweis: Strings sind KEINE Heap-Objekte – sie sind unveränderlich und
/// werden von der .NET-Garbage-Collection verwaltet. Das ist eine bewusste
/// Vereinfachung dieses Lernprojekts (die Helix-GC verwaltet nur die
/// veränderlichen Objekte: Instanzen und Arrays).
/// </summary>
public abstract class HelixObject
{
    /// <summary>Mark-Bit der aktuellen GC-Runde (wird nach dem Sweep zurückgesetzt).</summary>
    public bool Marked { get; set; }
}
