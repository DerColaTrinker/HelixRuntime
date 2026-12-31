using Helix.Common;

namespace Helix.Runtime;

/// <summary>Eine Property einer geladenen Klasse (für Reflexion/Debugger).</summary>
public sealed class RuntimeProperty
{
    public string Name { get; }
    public string TypeRef { get; }
    public MemberFlags Flags { get; }
    public RuntimeMethod? Getter { get; }
    public RuntimeMethod? Setter { get; }
    public RuntimeType DeclaringType { get; }

    public RuntimeProperty(string name, string typeRef, MemberFlags flags, RuntimeType declaringType,
        RuntimeMethod? getter, RuntimeMethod? setter)
    {
        Name = name;
        TypeRef = typeRef;
        Flags = flags;
        DeclaringType = declaringType;
        Getter = getter;
        Setter = setter;
    }
}
