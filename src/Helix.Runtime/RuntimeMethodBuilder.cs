using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Der Zustand einer zur Laufzeit erzeugten Methode: Bytecode-Bytes und
/// die Referenz-Tabellen. Die Intrinsics von System.Reflection.Emit
/// füllen ihn; CreateDelegate macht daraus eine ausführbare Methode.
/// </summary>
internal sealed class RuntimeMethodBuilder
{
    public string Name = "";
    public string ReturnTypeName = "";
    public List<string> ParamTypeNames = new();
    public List<byte> Code = new();
    public List<string> Strings = new();
    public List<string> TypeRefs = new();
    public List<MethodRefEntry> MethodRefs = new();
    public List<FieldRefEntry> FieldRefs = new();
    public Dictionary<int, int> LabelOffsets = new();
    public List<(int Position, int Label)> Pending = new();
    public int NextLabel;
}
