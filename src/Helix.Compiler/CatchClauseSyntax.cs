namespace Helix.Compiler;

/// <summary>
/// Eine catch-Klausel. Typ == null bedeutet "catch { }" (fängt alles).
/// </summary>
public sealed class CatchClauseSyntax : SyntaxNode
{
    /// <summary>Typverweis der gefangenen Ausnahme oder null bei "catch { }".</summary>
    public TypeSyntax? CatchType { get; }

    /// <summary>Name der Ausnahmevariablen oder null.</summary>
    public string? VariableName { get; }

    /// <summary>Vom Binder aufgelöster Ausnahmetyp (der Emitter liest diesen).</summary>
    public TypeSymbol? BoundCatchType { get; set; }

    /// <summary>
    /// Vom Binder erzeugtes Symbol der Ausnahmevariablen (der Emitter liest
    /// dieses — wichtig für erfasste Variablen mit CapturedField).
    /// </summary>
    public LocalSymbol? BoundVariable { get; set; }

    public BlockSyntax Body { get; }

    public CatchClauseSyntax(TypeSyntax? catchType, string? variableName, BlockSyntax body, SourceSpan span)
    {
        CatchType = catchType;
        VariableName = variableName;
        Body = body;
        Span = span;
    }
}
