namespace Helix.Compiler;

/// <summary>
/// Basisklasse aller Symbole (typisierte Namen): Typen, Felder, Methoden,
/// Properties, Parameter, lokale Variablen und eingebaute Member.
/// Der Binder erzeugt Symbole und verknüpft sie mit dem AST.
/// </summary>
public abstract class Symbol
{
    /// <summary>Name des Symbols, wie er im Quellcode steht.</summary>
    public abstract string Name { get; set; }

    /// <summary>Beschreibung für Fehlermeldungen, z. B. "Feld" oder "Methode".</summary>
    public abstract string KindName { get; }
}
