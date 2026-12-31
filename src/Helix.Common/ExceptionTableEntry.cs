namespace Helix.Common;

/// <summary>
/// Ein Eintrag in der Ausnahmetabelle einer Methode.
///
/// Der Emitter schreibt für jedes try/catch einen Eintrag: Wenn während der
/// Ausführung des Bereichs [TryStart, TryEnd) eine Ausnahme fliegt und ihr
/// Typ zu CatchTypeRef passt (oder CatchTypeRefIndex = -1 für "fängt alles"),
/// springt die VM zu HandlerStart. HandlerStackDepth ist die Stapeltiefe, die
/// der Handler erwartet (der Stapel wird beim Eintritt in den Handler
/// bereinigt und die Ausnahme-Objektreferenz oben abgelegt).
/// </summary>
public sealed class ExceptionTableEntry
{
    /// <summary>Erste Instruktion des try-Bereichs (einschließlich).</summary>
    public int TryStart { get; set; }

    /// <summary>Erste Instruktion nach dem try-Bereich (ausschließlich).</summary>
    public int TryEnd { get; set; }

    /// <summary>Zielpunkt des Handlers (catch-Block).</summary>
    public int HandlerStart { get; set; }

    /// <summary>Stapeltiefe, die der Handler erwartet.</summary>
    public int HandlerStackDepth { get; set; }

    /// <summary>Index des Typverweises der gefangenen Ausnahme; -1 = fängt alles.</summary>
    public int CatchTypeRefIndex { get; set; } = -1;
}
