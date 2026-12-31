namespace Helix.Compiler;

/// <summary>"foreach (Tier t in liste) { ... }".</summary>
public sealed class ForEachStatementSyntax : StatementSyntax
{
    /// <summary>Geschriebener Typ der Schleifenvariablen.</summary>
    public TypeSyntax VariableType { get; }

    public string VariableName { get; }

    public ExpressionSyntax Collection { get; }

    public StatementSyntax Body { get; }

    // ---- Vom Binder gefüllte Annotationen (der Emitter liest sie) ----

    /// <summary>Das Symbol der Schleifenvariable.</summary>
    public LocalSymbol? BoundVariable { get; set; }

    /// <summary>GetEnumerator-Methode der Sammlung (bei IEnumerable).</summary>
    public MethodSymbol? BoundGetEnumerator { get; set; }

    /// <summary>MoveNext-Methode des Enumerators.</summary>
    public MethodSymbol? BoundMoveNext { get; set; }

    /// <summary>get_Current des Enumerators.</summary>
    public MethodSymbol? BoundGetCurrent { get; set; }

    /// <summary>true, wenn die Sammlung ein Array ist (Index-Desugaring).</summary>
    public bool IsArrayCollection { get; set; }

    /// <summary>true, wenn Current zum Variablentyp gecastet werden muss.</summary>
    public bool NeedsCast { get; set; }

    public ForEachStatementSyntax(TypeSyntax variableType, string variableName,
        ExpressionSyntax collection, StatementSyntax body, SourceSpan span)
    {
        VariableType = variableType;
        VariableName = variableName;
        Collection = collection;
        Body = body;
        Span = span;
    }
}
