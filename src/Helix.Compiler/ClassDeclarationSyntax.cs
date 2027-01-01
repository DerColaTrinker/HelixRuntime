namespace Helix.Compiler;

/// <summary>
/// Eine Klassendeklaration mit Modifiern, optionalem Basistyp und Membern.
/// </summary>
public sealed class ClassDeclarationSyntax : SyntaxNode
{
    /// <summary>Die geschriebenen Modifier-Token (public, static, ...).</summary>
    public List<HelixToken> Modifiers { get; } = new();

    /// <summary>Klassenname.</summary>
    public string Name { get; set; } = "";

    /// <summary>Typparameter-Namen ("class List<T>" -> ["T"]).</summary>
    public List<string> TypeParameters { get; } = new();

    /// <summary>true bei struct-Deklarationen (immutable, kein null, Wert-Semantik).</summary>
    public bool IsStruct { get; set; }

    /// <summary>
    /// true bei delegate-Deklarationen ("delegate int Vergleich(int a, int b)").
    /// Der Delegat wird als Typ mit einer einzigen Signatur-Methode ".invoke"
    /// abgebildet; Instanzen erzeugt die VM (NewDelegate).
    /// </summary>
    public bool IsDelegate { get; set; }
    /// <summary>///-Dokumentation direkt über der Deklaration (ohne ///); "" wenn keine.</summary>
    public string Doc { get; set; } = "";

    /// <summary>Attribute in eckigen Klammern ([Test], [Ignore("…")], …).</summary>
    public List<AttributeSyntax> Attributes { get; } = new();

    /// <summary>Geschriebener Basisklassenname oder null.</summary>
    public string? BaseName { get; set; }

    /// <summary>
    /// Erweiterungsklasse: Geschriebener Empfänger-Typ ("string" in
    /// "extension class X(string stg)") oder null.
    /// </summary>
    public TypeSyntax? ExtensionReceiverType { get; set; }

    /// <summary>Erweiterungsklasse: Geschriebener Empfänger-Name ("stg").</summary>
    public string? ExtensionReceiverName { get; set; }

    /// <summary>true, wenn "extension" als Klassen-Modifikator geschrieben wurde.</summary>
    public bool IsExtension => Modifiers.Any(m => m.Kind == HelixTokenKind.ExtensionKw);

    /// <summary>Geschriebene Interface-Namen ("class X : Base, I1, I2").</summary>
    public List<string> InterfaceNames { get; } = new();

    /// <summary>Alle Member (Felder, Methoden, Konstruktoren, Properties).</summary>
    public List<MemberDeclarationSyntax> Members { get; } = new();

    /// <summary>Voll qualifizierter Name, vom Binder gesetzt (Namespace + Name).</summary>
    public string FullName => _fullName;
    private string _fullName = "";

    public void SetFullName(string fullName) => _fullName = fullName;
}
