using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Eine geladene Methode: Signatur, Flags und – wenn vorhanden – der
/// Bytecode samt Debug-Informationen und Ausnahmetabelle.
/// </summary>
public sealed class RuntimeMethod
{
    public string Name { get; }
    public string ReturnTypeRef { get; }
    public string[] ParamTypeRefs { get; }
    public MemberFlags Flags { get; }
    public RuntimeType DeclaringType { get; }

    /// <summary>Anzahl lokaler Slots (this + Parameter + Locals).</summary>
    public int LocalCount { get; }

    /// <summary>Geschätzte Stapeltiefe (die VM wächst den Stapel bei Bedarf).</summary>
    public int MaxStack { get; }

    /// <summary>Der Bytecode; null bei abstract- oder extern-Methoden.</summary>
    public byte[]? Code { get; }

    public List<ExceptionTableEntry> Exceptions { get; }
    public List<DebugLineEntry> Lines { get; }
    public List<LocalNameEntry> LocalNames { get; }
    public List<string> SourceFiles { get; }

    public RuntimeMethod(string name, string returnTypeRef, string[] paramTypeRefs, MemberFlags flags,
        RuntimeType declaringType, int localCount, int maxStack, byte[]? code,
        List<ExceptionTableEntry> exceptions, List<DebugLineEntry> lines,
        List<LocalNameEntry> localNames, List<string> sourceFiles)
    {
        Name = name;
        ReturnTypeRef = returnTypeRef;
        ParamTypeRefs = paramTypeRefs;
        Flags = flags;
        DeclaringType = declaringType;
        LocalCount = localCount;
        MaxStack = maxStack;
        Code = code;
        Exceptions = exceptions;
        Lines = lines;
        LocalNames = localNames;
        SourceFiles = sourceFiles;
    }

    public bool IsStatic => Flags.HasFlag(MemberFlags.Static);
    public bool IsAbstract => Flags.HasFlag(MemberFlags.Abstract);
    public bool IsConstructor => Name == ".ctor";
    public bool IsStaticConstructor => Name == ".cctor";

    /// <summary>Ist die Methode extern (Intrinsic der Runtime)?</summary>
    public bool IsExtern => Code == null && !IsAbstract;

    /// <summary>Name des Intrinsics im Format "Typ::Methode".</summary>
    public string IntrinsicName => DeclaringType.FullName + "::" + Name;

    /// <summary>
    /// Suchen die Parameter übereinstimmend mit den gegebenen Typverweisen aus?
    /// "*" ist Wildcard (Typparameter-Ziele: zur Laufzeit unbestimmt, typgelöscht).
    /// Typparameter der deklarierenden generischen Definition ("T" in
    /// "OrderedSequence<T>") matchen als Wildcards strukturell: Der Aufrufer
    /// trägt die substituierten Argumente ("Func<Demo.Person, string>").
    /// </summary>
    public bool MatchesSignature(IReadOnlyList<string> paramTypeRefs, HashSet<string>? typparameter = null)
    {
        if (ParamTypeRefs.Length != paramTypeRefs.Count) return false;
        for (int i = 0; i < paramTypeRefs.Count; i++)
        {
            if (ParamTypeRefs[i] == "*" || paramTypeRefs[i] == "*") continue;
            if (ParamTypeRefs[i] == paramTypeRefs[i]) continue;
            if (typparameter != null && MatchedStrukturell(ParamTypeRefs[i], paramTypeRefs[i], typparameter)) continue;
            return false;
        }
        return true;
    }

    /// <summary>Strukturgleichheit: gleiche Basis + Arity; Definitions-Typparameter als Wildcards.</summary>
    private static bool MatchedStrukturell(string runtime, string declared, HashSet<string> typparameter)
    {
        int ltR = runtime.IndexOf('<');
        int ltD = declared.IndexOf('<');
        if (ltR <= 0 || ltD <= 0) return false;
        if (runtime[..ltR] != declared[..ltD]) return false;
        var argsR = ArchiveSet.SplitGenericArgs(runtime[(ltR + 1)..^1]);
        var argsD = ArchiveSet.SplitGenericArgs(declared[(ltD + 1)..^1]);
        if (argsR.Count != argsD.Count) return false;
        for (int k = 0; k < argsR.Count; k++)
        {
            if (typparameter.Contains(argsR[k].Trim())) continue; // Wildcard
            if (argsR[k].Trim() != argsD[k].Trim()) return false;
        }
        return true;
    }
}
