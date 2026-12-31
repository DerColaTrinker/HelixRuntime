using Helix.Common;

namespace Helix.Compiler;

/// <summary>
/// Der CodeBuffer sammelt die Bytes des Bytecodes einer Methode und löst
/// Sprungmarken auf. Sprünge benutzen absolute Offsets: Der Emitter legt
/// Marken an ("hier steht Label 3") und patched die Sprungziele am Ende.
/// </summary>
public sealed class CodeBuffer
{
    private readonly List<byte> _code = new();
    private readonly Dictionary<int, int> _labelOffsets = new();
    private readonly List<(int PatchPosition, int Label)> _pending = new();
    private int _nextLabelId;

    /// <summary>Aktueller Byte-Offset (Position der nächsten Instruktion).</summary>
    public int Offset => _code.Count;

    /// <summary>Hängt einen Opcode an und liefert seinen Offset.</summary>
    public int Op(HelixOpCode op)
    {
        int offset = _code.Count;
        _code.Add((byte)op);
        return offset;
    }

    /// <summary>Hängt eine 32-Bit-Ganzzahl (Little Endian) an.</summary>
    public void I4(int value)
    {
        _code.Add((byte)value);
        _code.Add((byte)(value >> 8));
        _code.Add((byte)(value >> 16));
        _code.Add((byte)(value >> 24));
    }

    /// <summary>Hängt einen 16-Bit-Wert an.</summary>
    public void U16(ushort value)
    {
        _code.Add((byte)value);
        _code.Add((byte)(value >> 8));
    }

    /// <summary>Hängt eine 64-Bit-Ganzzahl an (für IEEE-doubles via LdcR8).</summary>
    public void I8(long value)
    {
        for (int i = 0; i < 8; i++)
        {
            _code.Add((byte)(value >> (i * 8)));
        }
    }

    /// <summary>Hängt einen 32-Bit-Wert an.</summary>
    public void U32(int value) => I4(value);

    /// <summary>
    /// Erzeugt eine neue Sprungmarke. Wichtig: eigene, monoton steigende ID –
    /// die Anzahl der BISHER MARKIERTEN Labels wäre keine eindeutige ID
    /// (zwei frische Labels hätten dieselbe Nummer).
    /// </summary>
    public int NewLabel() => _nextLabelId++;

    /// <summary>Setzt eine Marke auf die aktuelle Position.</summary>
    public void MarkLabel(int label) => _labelOffsets[label] = _code.Count;

    /// <summary>
    /// Emitiert einen Sprung zu einer (noch nicht bekannten) Marke.
    /// Die Zieladresse wird beim Auflösen eingesetzt.
    /// </summary>
    public void Branch(HelixOpCode op, int label)
    {
        Op(op);
        _pending.Add((_code.Count, label));
        U32(0); // Platzhalter
    }

    /// <summary>Ersetzt alle Platzhalter durch die tatsächlichen Marken-Offsets.</summary>
    public void ResolveLabels()
    {
        foreach (var (pos, label) in _pending)
        {
            if (!_labelOffsets.TryGetValue(label, out int target))
                throw new InvalidOperationException($"Sprungmarke {label} wurde nie gesetzt.");
            _code[pos] = (byte)target;
            _code[pos + 1] = (byte)(target >> 8);
            _code[pos + 2] = (byte)(target >> 16);
            _code[pos + 3] = (byte)(target >> 24);
        }
        _pending.Clear();
    }

    /// <summary>Der fertige Bytecode.</summary>
    public byte[] ToArray()
    {
        ResolveLabels();
        return _code.ToArray();
    }
}
