using Helix.Common;

namespace Helix.Runtime;

/// <summary>Ein Feld einer geladenen Klasse.</summary>
public sealed class RuntimeField
{
    public string Name { get; }
    public string TypeRef { get; }
    public MemberFlags Flags { get; }

    /// <summary>Slot im Feld-Array der Instanz (bei Instanzfeldern).</summary>
    public int Slot { get; }

    /// <summary>Slot im statischen Speicher des Typs (bei statischen Feldern).</summary>
    public int StaticSlot { get; }

    /// <summary>Die Klasse, die das Feld deklariert.</summary>
    public RuntimeType DeclaringType { get; }

    public RuntimeField(string name, string typeRef, MemberFlags flags, RuntimeType declaringType,
        int slot, int staticSlot)
    {
        Name = name;
        TypeRef = typeRef;
        Flags = flags;
        DeclaringType = declaringType;
        Slot = slot;
        StaticSlot = staticSlot;
    }

    public bool IsStatic => Flags.HasFlag(MemberFlags.Static);
    public bool IsConst => Flags.HasFlag(MemberFlags.Const);
}
