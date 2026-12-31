namespace Helix.Common;

/// <summary>
/// Serialisiert eine <see cref="TypeDefinition"/> in das binäre .hxt-Format.
///
/// Aufbau einer .hxt-Datei (alles Little-Endian, Strings mit 7-Bit-Länge):
///   "HXT1" | Typname | Flags | Basistyp-Verweis
///   Felder | Methoden (inkl. Bytecode, Ausnahmen, Debug-Infos) | Properties
///   Typverweis-Tabelle | String-Tabelle | Methoden-Referenzen | Feld-Referenzen
/// </summary>
public static class TypeFileWriter
{
    /// <summary>Schreibt die Typdefinition in den Stream.</summary>
    public static void Write(TypeDefinition type, Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);

        writer.Write(HelixFormat.TypeFileMagic);
        writer.Write(type.FullName);
        writer.Write((ushort)type.Flags);
        writer.Write(type.BaseTypeRef);
        writer.Write(type.InterfaceRefs.Count);
        foreach (string iface in type.InterfaceRefs) writer.Write(iface);
        writer.Write(type.Doc);
        WriteAttributes(writer, type.Attributes);

        WriteFields(writer, type.Fields);
        WriteMethods(writer, type.Methods);
        WriteProperties(writer, type.Properties);

        StringTable.Write(writer, type.TypeRefs);
        StringTable.Write(writer, type.Strings);
        WriteMethodRefs(writer, type.MethodRefs);
        WriteFieldRefs(writer, type.FieldRefs);

        writer.Flush();
    }

    /// <summary>Schreibt eine Attributliste (Name + typisiertes Literal-Argument).</summary>
    public static void WriteAttributes(BinaryWriter w, IReadOnlyList<AttributeEntry> attributes)
    {
        w.Write(attributes.Count);
        foreach (var a in attributes)
        {
            w.Write(a.Name);
            w.Write(a.Kind);
            w.Write(a.IntValue);
            w.Write(a.DoubleValue);
            w.Write(a.CharValue);
            w.Write(a.StringValue);
        }
    }

    private static void WriteFields(BinaryWriter w, IReadOnlyList<FieldDefinition> fields)
    {
        w.Write(fields.Count);
        foreach (var f in fields)
        {
            w.Write(f.Name);
            w.Write(f.TypeRef);
            w.Write((ushort)f.Flags);
            w.Write(f.Doc);
            WriteAttributes(w, f.Attributes);
            // Konstantenwert nur bei const-Feldern (für die Doku im Archiv).
            if (f.Constant is null) { w.Write((byte)0); }
            else if (f.Constant is int i) { w.Write((byte)1); w.Write(i); }
            else if (f.Constant is bool b) { w.Write((byte)2); w.Write(b); }
            else if (f.Constant is string s) { w.Write((byte)3); w.Write(s); }
            else { w.Write((byte)0); }
        }
    }

    private static void WriteMethods(BinaryWriter w, IReadOnlyList<MethodDefinition> methods)
    {
        w.Write(methods.Count);
        foreach (var m in methods)
        {
            w.Write(m.Name);
            w.Write(m.ReturnTypeRef);
            w.Write((ushort)m.Flags);
            w.Write(m.ParamTypeRefs.Count);
            foreach (string p in m.ParamTypeRefs) w.Write(p);
            w.Write(m.TypeParameters.Count);
            foreach (string tp in m.TypeParameters) w.Write(tp);
            w.Write(m.Doc);
            WriteAttributes(w, m.Attributes);
            w.Write((ushort)m.LocalCount);
            w.Write((ushort)m.MaxStack);

            if (m.Code is null)
            {
                w.Write((byte)0); // kein Rumpf: abstract oder extern
            }
            else
            {
                w.Write((byte)1);
                w.Write(m.Code.Length);
                w.Write(m.Code);
            }

            // Ausnahmetabelle
            w.Write(m.Exceptions.Count);
            foreach (var e in m.Exceptions)
            {
                w.Write(e.TryStart);
                w.Write(e.TryEnd);
                w.Write(e.HandlerStart);
                w.Write(e.HandlerStackDepth);
                w.Write(e.CatchTypeRefIndex);
            }

            // Zeilentabelle
            w.Write(m.Lines.Count);
            foreach (var l in m.Lines)
            {
                w.Write(l.IlOffset);
                w.Write(l.SourceFileIndex);
                w.Write(l.Line);
            }

            // Namen der lokalen Variablen
            w.Write(m.LocalNames.Count);
            foreach (var n in m.LocalNames)
            {
                w.Write((ushort)n.Slot);
                w.Write(n.Name);
            }

            // Quelldateien der Zeilentabelle
            w.Write(m.SourceFiles.Count);
            foreach (string f in m.SourceFiles) w.Write(f);

            // Default-Werte optionaler Parameter
            w.Write(m.ParamDefaults.Count);
            foreach (var d in m.ParamDefaults)
            {
                w.Write(d.Kind);
                w.Write(d.IntValue);
                w.Write(d.DoubleValue);
                w.Write(d.StringValue);
            }
        }
    }

    private static void WriteProperties(BinaryWriter w, IReadOnlyList<PropertyDefinition> properties)
    {
        w.Write(properties.Count);
        foreach (var p in properties)
        {
            w.Write(p.Name);
            w.Write(p.TypeRef);
            w.Write((ushort)p.Flags);
            w.Write(p.GetterName);
            w.Write(p.SetterName);
            w.Write(p.Doc);
            WriteAttributes(w, p.Attributes);
        }
    }

    private static void WriteMethodRefs(BinaryWriter w, IReadOnlyList<MethodRefEntry> refs)
    {
        w.Write(refs.Count);
        foreach (var r in refs)
        {
            w.Write(r.TypeRefIndex);
            w.Write(r.Name);
            w.Write(r.ParamTypeRefIndices.Length);
            foreach (int p in r.ParamTypeRefIndices) w.Write(p);
        }
    }

    private static void WriteFieldRefs(BinaryWriter w, IReadOnlyList<FieldRefEntry> refs)
    {
        w.Write(refs.Count);
        foreach (var r in refs)
        {
            w.Write(r.TypeRefIndex);
            w.Write(r.Name);
        }
    }
}
