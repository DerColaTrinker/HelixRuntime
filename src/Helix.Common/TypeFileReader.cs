namespace Helix.Common;

/// <summary>
/// Liest eine .hxt-Typdatei zurück in eine <see cref="TypeDefinition"/>.
/// Das Gegenstück zu <see cref="TypeFileWriter"/>; die Layout-Definition
/// steht dort im Kommentar.
/// </summary>
public static class TypeFileReader
{
    /// <summary>Liest eine Attributliste (Spiegelbild zu TypeFileWriter.WriteAttributes).</summary>
    private static List<AttributeEntry> ReadAttributes(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        var liste = new List<AttributeEntry>(count);
        for (int i = 0; i < count; i++)
        {
            liste.Add(new AttributeEntry
            {
                Name = reader.ReadString(),
                Kind = reader.ReadByte(),
                IntValue = reader.ReadInt64(),
                DoubleValue = reader.ReadDouble(),
                CharValue = reader.ReadChar(),
                StringValue = reader.ReadString(),
            });
        }
        return liste;
    }

    /// <summary>Liest eine Typdefinition aus dem Stream.</summary>
    public static TypeDefinition Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);

        byte[] magic = reader.ReadBytes(4);
        if (magic.Length != 4 || magic[0] != HelixFormat.TypeFileMagic[0] || magic[1] != HelixFormat.TypeFileMagic[1]
            || magic[2] != HelixFormat.TypeFileMagic[2] || magic[3] != HelixFormat.TypeFileMagic[3])
        {
            throw new InvalidDataException("Keine gültige Helix-Typdatei (falsche Signatur).");
        }

        var type = new TypeDefinition
        {
            FullName = reader.ReadString(),
            Flags = (TypeFlags)reader.ReadUInt16(),
            BaseTypeRef = reader.ReadString(),
        };
        int interfaceCount = reader.ReadInt32();
        for (int i = 0; i < interfaceCount; i++) type.InterfaceRefs.Add(reader.ReadString());
        type.Doc = reader.ReadString();
        type.Attributes.AddRange(ReadAttributes(reader));

        int fieldCount = reader.ReadInt32();
        for (int i = 0; i < fieldCount; i++)
        {
            var field = new FieldDefinition
            {
                Name = reader.ReadString(),
                TypeRef = reader.ReadString(),
                Flags = (MemberFlags)reader.ReadUInt16(),
                Doc = reader.ReadString(),
            };
            field.Attributes.AddRange(ReadAttributes(reader));
            byte constKind = reader.ReadByte();
            field.Constant = constKind switch
            {
                1 => reader.ReadInt32(),
                2 => reader.ReadBoolean(),
                3 => reader.ReadString(),
                _ => null,
            };
            type.Fields.Add(field);
        }

        int methodCount = reader.ReadInt32();
        for (int i = 0; i < methodCount; i++)
        {
            var m = new MethodDefinition
            {
                Name = reader.ReadString(),
                ReturnTypeRef = reader.ReadString(),
                Flags = (MemberFlags)reader.ReadUInt16(),
            };
            int paramCount = reader.ReadInt32();
            for (int p = 0; p < paramCount; p++) m.ParamTypeRefs.Add(reader.ReadString());
            int typeParamCount = reader.ReadInt32();
            for (int tp = 0; tp < typeParamCount; tp++) m.TypeParameters.Add(reader.ReadString());
            m.Doc = reader.ReadString();
            m.Attributes.AddRange(ReadAttributes(reader));
            m.LocalCount = reader.ReadUInt16();
            m.MaxStack = reader.ReadUInt16();

            byte bodyKind = reader.ReadByte();
            if (bodyKind == 1)
            {
                int codeLen = reader.ReadInt32();
                m.Code = reader.ReadBytes(codeLen);
            }

            int excCount = reader.ReadInt32();
            for (int e = 0; e < excCount; e++)
            {
                m.Exceptions.Add(new ExceptionTableEntry
                {
                    TryStart = reader.ReadInt32(),
                    TryEnd = reader.ReadInt32(),
                    HandlerStart = reader.ReadInt32(),
                    HandlerStackDepth = reader.ReadInt32(),
                    CatchTypeRefIndex = reader.ReadInt32(),
                });
            }

            int lineCount = reader.ReadInt32();
            for (int l = 0; l < lineCount; l++)
            {
                m.Lines.Add(new DebugLineEntry
                {
                    IlOffset = reader.ReadInt32(),
                    SourceFileIndex = reader.ReadInt32(),
                    Line = reader.ReadInt32(),
                });
            }

            int nameCount = reader.ReadInt32();
            for (int n = 0; n < nameCount; n++)
            {
                m.LocalNames.Add(new LocalNameEntry
                {
                    Slot = reader.ReadUInt16(),
                    Name = reader.ReadString(),
                });
            }

            int fileCount = reader.ReadInt32();
            for (int f = 0; f < fileCount; f++) m.SourceFiles.Add(reader.ReadString());

            int defaultCount = reader.ReadInt32();
            for (int d = 0; d < defaultCount; d++)
            {
                m.ParamDefaults.Add(new ParameterDefaultValue
                {
                    Kind = reader.ReadByte(),
                    IntValue = reader.ReadInt32(),
                    DoubleValue = reader.ReadDouble(),
                    StringValue = reader.ReadString(),
                });
            }

            type.Methods.Add(m);
        }

        int propCount = reader.ReadInt32();
        for (int i = 0; i < propCount; i++)
        {
            var prop = new PropertyDefinition
            {
                Name = reader.ReadString(),
                TypeRef = reader.ReadString(),
                Flags = (MemberFlags)reader.ReadUInt16(),
                GetterName = reader.ReadString(),
                SetterName = reader.ReadString(),
                Doc = reader.ReadString(),
            };
            prop.Attributes.AddRange(ReadAttributes(reader));
            type.Properties.Add(prop);
        }

        type.TypeRefs = StringTable.Read(reader);
        type.Strings = StringTable.Read(reader);

        int methodRefCount = reader.ReadInt32();
        for (int i = 0; i < methodRefCount; i++)
        {
            int typeRef = reader.ReadInt32();
            string name = reader.ReadString();
            int paramCount = reader.ReadInt32();
            var paramRefs = new int[paramCount];
            for (int p = 0; p < paramCount; p++) paramRefs[p] = reader.ReadInt32();
            type.MethodRefs.Add(new MethodRefEntry { TypeRefIndex = typeRef, Name = name, ParamTypeRefIndices = paramRefs });
        }

        int fieldRefCount = reader.ReadInt32();
        for (int i = 0; i < fieldRefCount; i++)
        {
            type.FieldRefs.Add(new FieldRefEntry
            {
                TypeRefIndex = reader.ReadInt32(),
                Name = reader.ReadString(),
            });
        }

        return type;
    }
}
