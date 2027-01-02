using Helix.Common;

namespace Helix.Runtime;

/// <summary>
/// Die Intrinsics: die rohen Fähigkeiten der Runtime, die die
/// Basisklassenbibliothek über externe Methoden aufruft.
///
/// Bewusst MINIMAL gehalten – all, was sich in HCS ausdrücken lässt, steht
/// in der BCL (z. B. int.Parse, Math.*, Convert.*). Übrig bleiben:
///
///   Konsole:       WriteLine, Write, ReadLine (I/O + Wertformatierung)
///   Speicher:      GC.Collect (Zugriff auf den Heap)
///   Prozess:       Environment.Exit
///   Typinfo:       Object.GetType (die VM kennt ihre Laufzeit-Typen)
///   String-Basis:  Length, Substring, ToUpper/ToLower, Contains, IndexOf,
///                  Replace, Trim, StartsWith/EndsWith, Split
///                  (ohne char-Typ kann HCS Zeichen nicht direkt lesen)
///   int -> string: Int32.ToString (digitweise ausgeben geht ohne char nicht)
///
/// Namensschema: "Namespace.Typ::Methode" – exakt so, wie die externe
/// Methode in der BCL deklariert ist. Empfänger-Methoden bekommen den
/// Empfänger als erstes Argument übergeben.
/// </summary>
public static class BuiltinIntrinsics
{
    /// <summary>Registriert alle Intrinsics an der VM.</summary>
    public static void RegisterAll(IntrinsicRegistry registry, VirtualMachine vm)
    {
        // ---- System.Console ------------------------------------------------
        registry.Register("System.Console::WriteLine", 1, (_, args) =>
        {
            vm.Out.WriteLine(vm.ToDisplayString(args[0]));
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.Console::Write", 1, (_, args) =>
        {
            vm.Out.Write(vm.ToDisplayString(args[0]));
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.Console::ReadLine", 0, (_, _) =>
        {
            return vm.In.ReadLine();
        });
        registry.Register("System.Console::WriteError", 1, (_, args) =>
        {
            vm.Error.Write(vm.ToDisplayString(args[0]));
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.Console::WriteErrorLine", 1, (_, args) =>
        {
            vm.Error.WriteLine(vm.ToDisplayString(args[0]));
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.IO.File ------------------------------------------------
        registry.Register("System.IO.File::ReadAllText", 1, (machine, args) =>
        {
            try { return System.IO.File.ReadAllText((string)args[0]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.File::WriteAllText", 2, (machine, args) =>
        {
            try { System.IO.File.WriteAllText((string)args[0]!, (string)args[1]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.IO.File::ReadAllLines", 1, (machine, args) =>
        {
            try
            {
                string[] lines = System.IO.File.ReadAllLines((string)args[0]!);
                var array = vm.Heap.AllocateArray("string", lines.Length);
                for (int i = 0; i < lines.Length; i++) array.Data[i] = lines[i];
                return array;
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.File::Exists", 1, (_, args) =>
            System.IO.File.Exists((string)args[0]!));
        registry.Register("System.IO.File::Delete", 1, (machine, args) =>
        {
            try { System.IO.File.Delete((string)args[0]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.IO.Directory ------------------------------------------------
        registry.Register("System.IO.Directory::Exists", 1, (_, args) =>
            System.IO.Directory.Exists((string)args[0]!));
        registry.Register("System.IO.Directory::CreateDirectory", 1, (machine, args) =>
        {
            try { System.IO.Directory.CreateDirectory((string)args[0]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.IO.Directory::GetFiles", 1, (machine, args) =>
        {
            try
            {
                string[] files = System.IO.Directory.GetFiles((string)args[0]!);
                var array = vm.Heap.AllocateArray("string", files.Length);
                for (int i = 0; i < files.Length; i++) array.Data[i] = files[i];
                return array;
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.Directory::GetDirectories", 1, (machine, args) =>
        {
            try
            {
                string[] dirs = System.IO.Directory.GetDirectories((string)args[0]!);
                var array = vm.Heap.AllocateArray("string", dirs.Length);
                for (int i = 0; i < dirs.Length; i++) array.Data[i] = dirs[i];
                return array;
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.Directory::Delete", 1, (machine, args) =>
        {
            try { System.IO.Directory.Delete((string)args[0]!, recursive: true); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.Random ------------------------------------------------
        registry.Register("System.Random::Next", 0, (_, _) => _random.Next());
        registry.Register("System.Random::NextMax", 1, (_, args) => _random.Next((int)args[0]!));
        registry.Register("System.Random::NextRange", 2, (_, args) =>
            _random.Next((int)args[0]!, (int)args[1]!));
        registry.Register("System.Random::NextDouble", 0, (_, _) => _random.NextDouble());

        // ---- System.GC / System.Environment ------------------------------------------------
        registry.Register("System.GC::Collect", 0, (_, _) =>
        {
            vm.Heap.Collect();
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.Environment::Exit", 1, (_, args) =>
        {
            throw new ProcessExitSignal((int)args[0]!);
        });

        registry.Register("System.Environment::GetEnvironmentVariable", 1, (_, args) =>
        {
            return System.Environment.GetEnvironmentVariable((string)args[0]!);
        });

        registry.Register("System.Environment::GetOsName", 0, (_, _) =>
        {
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows)) return "windows";
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Linux)) return "linux";
            if (System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.OSX)) return "osx";
            return "unknown";
        });

        // ---- System.Activator ------------------------------------------------
        // Instanzen zur Laufzeit erzeugen (Reflection): Typ auflösen, den
        // Konstruktor mit passender Signatur suchen, Argumente wandeln und
        // den Konstruktor ausführen. EIN Intrinsic für beide BCL-Überladungen:
        // 1 Argument = parameterlos, 2 Argumente = Typname + Argument-Array
        // (das params-Desugaring hat die Box vorbereitet). Die Arg-Zahl am
        // Aufrufplatz bestimmt die VM über die deklarierte Signatur — der
        // Registry-Eintrag wird im Call-Pfad nicht nach ihr befragt.
        registry.Register("System.Activator::CreateInstance", 1, (machine, args) =>
        {
            // 2 Arg-Form: der params-Desugaring hat die Rest-Argumente als
            // HelixArray übergeben ("CreateInstance(name, a, b)" → [name, [a, b]]).
            object?[] constructorArgs = args.Length >= 2 && args[1] is HelixArray array
                ? array.Data
                : Array.Empty<object?>();
            return CreateInstanceInternal(machine, (string)args[0]!, constructorArgs);
        });

        // Eine Taste ohne Echo; bei umgeleiteter Eingabe liest der Fallback
        // ein Zeichen aus dem Injektions-Stream ('\0' am Stream-Ende).
        registry.Register("System.Console::ReadKey", 0, (machine, _) =>
        {
            try
            {
                return System.Console.ReadKey(true).KeyChar;
            }
            catch (System.InvalidOperationException)
            {
                int gelesen = machine.In.Read();
                return gelesen < 0 ? '\0' : (char)gelesen;
            }
        });

        // Monoton-Uhr (100 ns Ticks, wie in .NET) für die Stopwatch.
        registry.Register("System.Diagnostics.Stopwatch::GetTimestamp", 0, (_, _) =>
        {
            return (long)System.Diagnostics.Stopwatch.GetTimestamp();
        });

        // ---- System.Diagnostics.Process (externe Programme über Handles) ----
        registry.Register("System.Diagnostics.Process::Start", 2, (machine, args) =>
        {
            string file = (string)args[0]!;
            string argumente = (string)args[1]!;
            try
            {
                int handle = machine.ProcessStart(file, argumente);
                return machine.CreateInstanceWithFields("System.Diagnostics.Process", handle);
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidOperationException",
                    $"Prozess '{file} {argumente}' konnte nicht gestartet werden: {ex.Message}");
            }
        });

        registry.Register("System.Diagnostics.Process::WaitForExit", 1, (machine, args) =>
        {
            int handle = HandleOf(args[0]);
            var state = machine.GetRunningProcess(handle);
            try
            {
                state.Process.WaitForExit();
                return state.Process.ExitCode;
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidOperationException",
                    "Warten auf den Prozess fehlgeschlagen: " + ex.Message);
            }
        });

        registry.Register("System.Diagnostics.Process::ReadOutput", 1, (machine, args) =>
        {
            int handle = HandleOf(args[0]);
            var state = machine.GetRunningProcess(handle);
            return state.Output.ToString();
        });

        // ---- System.Object ------------------------------------------------
        registry.Register("System.Object::GetType", 1, (machine, args) =>
        {
            if (args[0] is HelixInstance instance)
            {
                return machine.CreateTypeInstance(instance.Type);
            }

            // Primitive Empfänger (int, long, …): der Laufzeit-Typ ergibt
            // sich aus dem Boxed-Wert (Brückenklasse der BCL).
            string bridgeName = args[0] switch
            {
                int => "System.Int32",
                long => "System.Int64",
                byte => "System.Byte",
                double => "System.Double",
                char => "System.Char",
                bool => "System.Boolean",
                string => "System.String",
                _ => "System.Object",
            };
            var brücke = machine.Archives.FindType(bridgeName)
                ?? throw machine.CreateIntrinsicThrow("System.InvalidOperationException",
                    $"Keine Brückenklasse '{bridgeName}' gefunden (BCL fehlt?).");
            return machine.CreateTypeInstance(brücke);
        });

        // ---- System.IO.FileStream (Datei-Streams über Handles) --------------
        // FileStream-Instanz -> Handle (Feld 0) -> offener Stream.
        static System.IO.FileStream FileFrom(VirtualMachine machine, object? value)
        {
            return machine.GetFile(HandleOf(value));
        }

        static int HandleOf(object? value)
        {
            if (value is HelixInstance instance && instance.Fields.Length > 0
                && instance.Fields[0] is int handle)
            {
                return handle;
            }
            throw new HelixRuntimeException("FileStream-Objekt ohne gültiges Handle.");
        }

        registry.Register("System.IO.File::OpenRead", 1, (machine, args) =>
        {
            string path = (string)args[0]!;
            try
            {
                int handle = machine.DateiÖffnen(path, 0);
                return machine.CreateInstanceWithFields("System.IO.FileStream", handle);
            }
            catch (HelixRuntimeException ex)
            {
                throw machine.CreateIntrinsicThrow("System.IOException", ex.Message.Replace("FILE_NOT_FOUND:", "Die Datei '").Replace("FILE_ERROR:", "") + "'");
            }
        });
        registry.Register("System.IO.File::OpenWrite", 1, (machine, args) =>
        {
            string path = (string)args[0]!;
            try
            {
                int handle = machine.DateiÖffnen(path, 1);
                return machine.CreateInstanceWithFields("System.IO.FileStream", handle);
            }
            catch (HelixRuntimeException ex)
            {
                throw machine.CreateIntrinsicThrow("System.IOException", ex.Message.Replace("FILE_NOT_FOUND:", "Die Datei '").Replace("FILE_ERROR:", "") + "'");
            }
        });
        registry.Register("System.IO.File::OpenAppend", 1, (machine, args) =>
        {
            string path = (string)args[0]!;
            try
            {
                int handle = machine.DateiÖffnen(path, 2);
                return machine.CreateInstanceWithFields("System.IO.FileStream", handle);
            }
            catch (HelixRuntimeException ex)
            {
                throw machine.CreateIntrinsicThrow("System.IOException", ex.Message.Replace("FILE_NOT_FOUND:", "Die Datei '").Replace("FILE_ERROR:", "") + "'");
            }
        });
        registry.Register("System.IO.FileStream::ReadBytes", 4, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            var buffer = (HelixArray)args[1]!;   // HCS byte[] = HelixArray (geboxte ints)
            int offset = (int)args[2]!;
            int count = (int)args[3]!;
            try
            {
                var temp = new byte[count];
                int read = stream.Read(temp, 0, count);
                for (int i = 0; i < read; i++) buffer.Data[offset + i] = (int)temp[i];
                return read;
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.FileStream::WriteBytes", 4, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            var buffer = (HelixArray)args[1]!;   // HCS byte[] = HelixArray (geboxte ints)
            int offset = (int)args[2]!;
            int count = (int)args[3]!;
            try
            {
                var temp = new byte[count];
                for (int i = 0; i < count; i++) temp[i] = (byte)(int)buffer.Data[offset + i]!;
                stream.Write(temp, 0, count);
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });
        registry.Register("System.IO.FileStream::SeekTo", 2, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            long position = (long)args[1]!;
            try { return stream.Seek(position, System.IO.SeekOrigin.Begin); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.FileStream::GetLength", 1, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            try { return stream.Length; }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.FileStream::GetPosition", 1, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            try { return stream.Position; }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IOException", ex.Message); }
        });
        registry.Register("System.IO.FileStream::CanDo", 2, (machine, args) =>
        {
            var stream = FileFrom(machine, args[0]);
            string art = (string)args[1]!;
            return art == "CanRead" ? stream.CanRead : stream.CanWrite;
        });
                registry.Register("System.IO.FileStream::HandleSchließen", 1, (machine, args) =>
        {
            machine.DateiSchließen(HandleOf(args[0]));
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.IO.Path (plattformkorrekte Pfade) -----------------------
        registry.Register("System.IO.Path::Combine", 2, (_, args) =>
            System.IO.Path.Combine((string)args[0]!, (string)args[1]!));
        registry.Register("System.IO.Path::GetFileName", 1, (_, args) =>
            System.IO.Path.GetFileName((string)args[0]!));
        registry.Register("System.IO.Path::GetExtension", 1, (_, args) =>
            System.IO.Path.GetExtension((string)args[0]!));
        registry.Register("System.IO.Path::GetDirectoryName", 1, (_, args) =>
            System.IO.Path.GetDirectoryName((string)args[0]!) ?? "");

        // ---- System.Delegate (Basisklasse aller Delegat-Typen) ------------
        registry.Register("System.Delegate::GetName", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate del)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "GetName kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return del.Method.Name;
        });
        registry.Register("System.Delegate::GetTarget", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate del)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "GetTarget kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return del.Target;
        });
        registry.Register("System.Delegate::ToString", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate del)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "ToString kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return "delegate: " + del.Method.Name;
        });

        // ---- System.Reflection ---------------------------------------------
        // Packages (= Assemblys in .NET) inspizieren: Metadaten lesen, ohne
        // das Package in die VM zu laden. Handles sind Indizes in die
        // Reflection-Registrierung der VM (Feld 0 der Wrapper-Instanzen).

        // Liest das Handle aus Feld 0 einer Reflection-Wrapper-Instanz.
        static int HandleFrom(object? value)
        {
            if (value is HelixInstance instance && instance.Fields.Length > 0
                && instance.Fields[0] is int h) return h;
            throw new HelixRuntimeException("Reflection-Objekt ohne gültiges Handle.");
        }
        static TypeDefinition TypeFrom(VirtualMachine machine, object? value)
            => machine.ReflectionGetType(HandleFrom(value));

        // Feld/Methode/Property per Index aus der Typdefinition (mit Bereichsprüfung).
        // Member-Wrapper (MethodInfo/FieldInfo/PropertyInfo): Typ-Handle und
        // Member-Index stecken in den Feldern der Empfänger-Instanz.
        static (Helix.Common.TypeDefinition definition, int index) WrapperFrom(
            VirtualMachine machine, object? value)
        {
            if (value is HelixInstance instance && instance.Fields.Length > 1
                && instance.Fields[0] is int typHandle && instance.Fields[1] is int index)
            {
                return (machine.ReflectionGetType(typHandle), index);
            }
            throw new HelixRuntimeException("Reflection-Member-Objekt ohne gültige Handles.");
        }
        static Helix.Common.MethodDefinition MethodWrapperOf(VirtualMachine machine, object? value)
        {
            var (definition, index) = WrapperFrom(machine, value);
            return definition.Methods[index];
        }
        static Helix.Common.FieldDefinition FieldWrapperOf(VirtualMachine machine, object? value)
        {
            var (definition, index) = WrapperFrom(machine, value);
            return definition.Fields[index];
        }
        static Helix.Common.PropertyDefinition PropertyWrapper(VirtualMachine machine, object? value)
        {
            var (definition, index) = WrapperFrom(machine, value);
            return definition.Properties[index];
        }
        // Attribut-Wert als Text (für das AttributeInfo-Wrapper-Objekt).
        static string attributText(Helix.Common.AttributeEntry a) => a.ValueAsText();

        static Helix.Common.FieldDefinition FieldFrom(VirtualMachine machine, object?[] args)
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Fields.Count)
                throw new HelixRuntimeException($"Feld-Index {index} liegt außerhalb (0..{definition.Fields.Count - 1}).");
            return definition.Fields[index];
        }
        static Helix.Common.MethodDefinition MethodFrom(VirtualMachine machine, object?[] args)
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Methods.Count)
                throw new HelixRuntimeException($"Methoden-Index {index} liegt außerhalb (0..{definition.Methods.Count - 1}).");
            return definition.Methods[index];
        }
        static Helix.Common.PropertyDefinition PropertyFrom(VirtualMachine machine, object?[] args)
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Properties.Count)
                throw new HelixRuntimeException($"Property-Index {index} liegt außerhalb (0..{definition.Properties.Count - 1}).");
            return definition.Properties[index];
        }

        // Package laden: nur zum Inspizieren (nicht Teil des Archiv-Sets).
        registry.Register("System.Reflection.Package::LoadPackage", 1, (machine, args) =>
        {
            string path = (string)args[0]!;
            try
            {
                var reader = new ArchiveReader(path);
                int handle = machine.ReflectionRegisterPackage(reader);
                return machine.CreateInstanceWithFields("System.Reflection.Package", handle);
            }
            catch (FileNotFoundException)
            {
                throw machine.CreateIntrinsicThrow("System.IOException",
                    $"Das Package '{path}' wurde nicht gefunden.");
            }
            catch (InvalidDataException ex)
            {
                throw machine.CreateIntrinsicThrow("System.IOException",
                    $"Das Package '{path}' ist kein gültiges Helix-Archiv: {ex.Message}");
            }
        });

        // Das laufende Package (die eigene Anwendung; Archive 0 im Archiv-Set).
        registry.Register("System.Reflection.Package::Current", 0, (machine, _) =>
        {
            var app = machine.Archives.Archives[0];
            int handle = machine.ReflectionRegisterPackage(app);
            return machine.CreateInstanceWithFields("System.Reflection.Package", handle);
        });

        registry.Register("System.Reflection.Package::GetName", 1, (machine, args) =>
            machine.ReflectionGetPackage(HandleFrom(args[0])).Manifest.Name);

        registry.Register("System.Reflection.Package::GetVersion", 1, (machine, args) =>
            machine.ReflectionGetPackage(HandleFrom(args[0])).Manifest.Version);

        registry.Register("System.Reflection.Package::GetPath", 1, (machine, args) =>
            machine.ReflectionGetPackage(HandleFrom(args[0])).DisplayName);

        registry.Register("System.Reflection.Package::GetTypeCount", 1, (machine, args) =>
            machine.ReflectionGetPackage(HandleFrom(args[0])).TypeNames.Count);

        registry.Register("System.Reflection.Package::GetTypeName", 2, (machine, args) =>
        {
            var reader = machine.ReflectionGetPackage(HandleFrom(args[0]));
            int index = (int)args[1]!;
            if (index < 0 || index >= reader.TypeNames.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Typindex {index} liegt außerhalb des Packages (0..{reader.TypeNames.Count - 1}).");
            return reader.TypeNames[index];
        });

        // TypeInfo zu einem voll qualifizierten Namen suchen (null, wenn fehlend).
        registry.Register("System.Reflection.Package::FindType", 2, (machine, args) =>
        {
            var reader = machine.ReflectionGetPackage(HandleFrom(args[0]));
            string fullName = (string)args[1]!;
            var definition = reader.TryReadType(fullName);
            if (definition is null) return null;
            int typHandle = machine.ReflectionRegisterType(definition);
            return machine.CreateInstanceWithFields("System.Reflection.TypeInfo", typHandle);
        });

        // ---- TypeInfo: Metadaten eines Typs --------------------------------
        registry.Register("System.Reflection.TypeInfo::GetFullName", 1, (machine, args) =>
            TypeFrom(machine, args[0]).FullName);

        registry.Register("System.Reflection.TypeInfo::GetBaseTypeName", 1, (machine, args) =>
            TypeFrom(machine, args[0]).BaseTypeRef);

        // Rohe Typ-Flags (siehe TypeInfo.GetFlags-Doku in der BCL).
        registry.Register("System.Reflection.TypeInfo::GetFlags", 1, (machine, args) =>
            (int)TypeFrom(machine, args[0]).Flags);

        registry.Register("System.Reflection.TypeInfo::GetInterfaceCount", 1, (machine, args) =>
            TypeFrom(machine, args[0]).InterfaceRefs.Count);

        registry.Register("System.Reflection.TypeInfo::GetInterfaceName", 2, (machine, args) =>
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.InterfaceRefs.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Interface-Index {index} liegt außerhalb (0..{definition.InterfaceRefs.Count - 1}).");
            return definition.InterfaceRefs[index];
        });

        // ---- Felder ---------------------------------------------------------
        registry.Register("System.Reflection.TypeInfo::GetFieldCount", 1, (machine, args) =>
            TypeFrom(machine, args[0]).Fields.Count);

        registry.Register("System.Reflection.TypeInfo::GetFieldName", 2, (machine, args) =>
            FieldFrom(machine, args).Name);

        registry.Register("System.Reflection.TypeInfo::GetFieldTypeName", 2, (machine, args) =>
            FieldFrom(machine, args).TypeRef);

        // Rohe Feld-Flags (MemberFlags, siehe BCL-Doku).
        registry.Register("System.Reflection.TypeInfo::GetFieldFlags", 2, (machine, args) =>
            (int)FieldFrom(machine, args).Flags);

        // ---- Methoden -------------------------------------------------------
        registry.Register("System.Reflection.TypeInfo::GetMethodCount", 1, (machine, args) =>
            TypeFrom(machine, args[0]).Methods.Count);

        registry.Register("System.Reflection.TypeInfo::GetMethodName", 2, (machine, args) =>
            MethodFrom(machine, args).Name);

        registry.Register("System.Reflection.TypeInfo::GetMethodReturnTypeName", 2, (machine, args) =>
            MethodFrom(machine, args).ReturnTypeRef);

        // Rohe Methoden-Flags (MemberFlags, siehe BCL-Doku).
        registry.Register("System.Reflection.TypeInfo::GetMethodFlags", 2, (machine, args) =>
            (int)MethodFrom(machine, args).Flags);

        registry.Register("System.Reflection.TypeInfo::GetMethodParameterCount", 2, (machine, args) =>
            MethodFrom(machine, args).ParamTypeRefs.Count);

        registry.Register("System.Reflection.TypeInfo::GetMethodParameterTypeName", 3, (machine, args) =>
        {
            var method = MethodFrom(machine, args);
            int index = (int)args[2]!;
            if (index < 0 || index >= method.ParamTypeRefs.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Parameter-Index {index} liegt außerhalb (0..{method.ParamTypeRefs.Count - 1}).");
            return method.ParamTypeRefs[index];
        });

        // ---- Dokumentation und Attribute ------------------------------------
        registry.Register("System.Reflection.TypeInfo::GetDocumentation", 1, (machine, args) =>
            TypeFrom(machine, args[0]).Doc);

        registry.Register("System.Reflection.TypeInfo::GetAttributeCount", 1, (machine, args) =>
            TypeFrom(machine, args[0]).Attributes.Count);

        registry.Register("System.Reflection.TypeInfo::GetAttribute", 2, (machine, args) =>
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Attributes.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Attribut-Index {index} liegt außerhalb (0..{definition.Attributes.Count - 1}).");
            var a = definition.Attributes[index];
            return machine.CreateInstanceWithFields("System.Reflection.AttributeInfo", a.Name, a.ValueAsText());
        });

        // ---- Properties -----------------------------------------------------
        registry.Register("System.Reflection.TypeInfo::GetPropertyCount", 1, (machine, args) =>
            TypeFrom(machine, args[0]).Properties.Count);

        registry.Register("System.Reflection.TypeInfo::GetPropertyName", 2, (machine, args) =>
            PropertyFrom(machine, args).Name);

        registry.Register("System.Reflection.TypeInfo::GetPropertyTypeName", 2, (machine, args) =>
            PropertyFrom(machine, args).TypeRef);

        // Property-Flags: MemberFlags plus Bit 4 = hat Getter, Bit 8 = hat Setter.
        registry.Register("System.Reflection.TypeInfo::GetPropertyFlags", 2, (machine, args) =>
        {
            var property = PropertyFrom(machine, args);
            int flags = (int)property.Flags;
            if (property.GetterName.Length > 0) flags |= 4;
            if (property.SetterName.Length > 0) flags |= 8;
            return flags;
        });

        // ---- Wrapper-Objekte (MethodInfo/FieldInfo/PropertyInfo) ------------
        registry.Register("System.Reflection.TypeInfo::GetMethod", 2, (machine, args) =>
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Methods.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Methoden-Index {index} liegt außerhalb (0..{definition.Methods.Count - 1}).");
            return machine.CreateInstanceWithFields("System.Reflection.MethodInfo",
                HandleFrom(args[0]), index);
        });

        registry.Register("System.Reflection.TypeInfo::GetField", 2, (machine, args) =>
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Fields.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Feld-Index {index} liegt außerhalb (0..{definition.Fields.Count - 1}).");
            return machine.CreateInstanceWithFields("System.Reflection.FieldInfo",
                HandleFrom(args[0]), index);
        });

        registry.Register("System.Reflection.TypeInfo::GetProperty", 2, (machine, args) =>
        {
            var definition = TypeFrom(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= definition.Properties.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Property-Index {index} liegt außerhalb (0..{definition.Properties.Count - 1}).");
            return machine.CreateInstanceWithFields("System.Reflection.PropertyInfo",
                HandleFrom(args[0]), index);
        });

        // ---- MethodInfo ------------------------------------------------------
        registry.Register("System.Reflection.MethodInfo::GetName", 1, (machine, args) =>
            MethodWrapperOf(machine, args[0]).Name);

        registry.Register("System.Reflection.MethodInfo::GetReturnTypeName", 1, (machine, args) =>
            MethodWrapperOf(machine, args[0]).ReturnTypeRef);

        registry.Register("System.Reflection.MethodInfo::GetParameterCount", 1, (machine, args) =>
            MethodWrapperOf(machine, args[0]).ParamTypeRefs.Count);

        registry.Register("System.Reflection.MethodInfo::GetParameterTypeName", 2, (machine, args) =>
        {
            var (definition, index) = WrapperFrom(machine, args[0]);
            var method = definition.Methods[index];
            int parameterIndex = (int)args[1]!;
            if (parameterIndex < 0 || parameterIndex >= method.ParamTypeRefs.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Parameter-Index {parameterIndex} liegt außerhalb (0..{method.ParamTypeRefs.Count - 1}).");
            return method.ParamTypeRefs[parameterIndex];
        });

        registry.Register("System.Reflection.MethodInfo::GetFlags", 1, (machine, args) =>
            (int)MethodWrapperOf(machine, args[0]).Flags);

        registry.Register("System.Reflection.MethodInfo::GetDocumentation", 1, (machine, args) =>
            MethodWrapperOf(machine, args[0]).Doc);

        registry.Register("System.Reflection.MethodInfo::GetAttributeCount", 1, (machine, args) =>
            MethodWrapperOf(machine, args[0]).Attributes.Count);

        registry.Register("System.Reflection.MethodInfo::GetAttribute", 2, (machine, args) =>
        {
            var method = MethodWrapperOf(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= method.Attributes.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Attribut-Index {index} liegt außerhalb (0..{method.Attributes.Count - 1}).");
            var a = method.Attributes[index];
            return machine.CreateInstanceWithFields("System.Reflection.AttributeInfo", a.Name, a.ValueAsText());
        });

        // ---- FieldInfo -------------------------------------------------------
        registry.Register("System.Reflection.FieldInfo::GetName", 1, (machine, args) =>
            FieldWrapperOf(machine, args[0]).Name);

        registry.Register("System.Reflection.FieldInfo::GetTypeName", 1, (machine, args) =>
            FieldWrapperOf(machine, args[0]).TypeRef);

        registry.Register("System.Reflection.FieldInfo::GetFlags", 1, (machine, args) =>
            (int)FieldWrapperOf(machine, args[0]).Flags);

        registry.Register("System.Reflection.FieldInfo::GetDocumentation", 1, (machine, args) =>
            FieldWrapperOf(machine, args[0]).Doc);

        registry.Register("System.Reflection.FieldInfo::GetAttributeCount", 1, (machine, args) =>
            FieldWrapperOf(machine, args[0]).Attributes.Count);

        registry.Register("System.Reflection.FieldInfo::GetAttribute", 2, (machine, args) =>
        {
            var feld = FieldWrapperOf(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= feld.Attributes.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Attribut-Index {index} liegt außerhalb (0..{feld.Attributes.Count - 1}).");
            var a = feld.Attributes[index];
            return machine.CreateInstanceWithFields("System.Reflection.AttributeInfo", a.Name, a.ValueAsText());
        });

        // ---- PropertyInfo ----------------------------------------------------
        registry.Register("System.Reflection.PropertyInfo::GetName", 1, (machine, args) =>
            PropertyWrapper(machine, args[0]).Name);

        registry.Register("System.Reflection.PropertyInfo::GetTypeName", 1, (machine, args) =>
            PropertyWrapper(machine, args[0]).TypeRef);

        registry.Register("System.Reflection.PropertyInfo::GetFlags", 1, (machine, args) =>
        {
            var (definition, index) = WrapperFrom(machine, args[0]);
            var property = definition.Properties[index];
            int flags = (int)property.Flags;
            if (property.GetterName.Length > 0) flags |= 4;
            if (property.SetterName.Length > 0) flags |= 8;
            return flags;
        });

        registry.Register("System.Reflection.PropertyInfo::GetDocumentation", 1, (machine, args) =>
            PropertyWrapper(machine, args[0]).Doc);

        registry.Register("System.Reflection.PropertyInfo::GetAttributeCount", 1, (machine, args) =>
            PropertyWrapper(machine, args[0]).Attributes.Count);

        registry.Register("System.Reflection.PropertyInfo::GetAttribute", 2, (machine, args) =>
        {
            var property = PropertyWrapper(machine, args[0]);
            int index = (int)args[1]!;
            if (index < 0 || index >= property.Attributes.Count)
                throw machine.CreateIntrinsicThrow("System.ArgumentOutOfRangeException",
                    $"Attribut-Index {index} liegt außerhalb (0..{property.Attributes.Count - 1}).");
            var a = property.Attributes[index];
            return machine.CreateInstanceWithFields("System.Reflection.AttributeInfo", a.Name, a.ValueAsText());
        });

        // ---- System.Int32 ------------------------------------------------

        // ---- System.Reflection.Emit (rohe Bytecode-Emission) ------------
        // Die Bausteine für zur Laufzeit erzeugten Code: Die BCL baut
        // darauf auf (DynamicMethod, RuntimeTreeCompiler). Die Builder-
        // Handles sind Indizes in machine.MethodBuilders.
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::Create", 3, (machine, args) =>
        {
            var builder = new RuntimeMethodBuilder
            {
                Name = (string)args[0]!,
                ReturnTypeName = (string)args[1]!,
            };
            if (args[2] is HelixArray parameter)
            {
                foreach (var p in parameter.Data)
                {
                    builder.ParamTypeNames.Add((string)p!);
                }
            }
            machine.MethodBuilders.Add(builder);
            return machine.MethodBuilders.Count - 1;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitOp", 2, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitU16", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            int op = (int)args[1]!;
            int value = (int)args[2]!;
            builder.Code.Add((byte)op);
            builder.Code.Add((byte)value);
            builder.Code.Add((byte)(value >> 8));
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitI4", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            int op = (int)args[1]!;
            int value = (int)args[2]!;
            builder.Code.Add((byte)op);
            builder.Code.AddRange(new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) });
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitU32", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            int op = (int)args[1]!;
            int value = (int)args[2]!;
            builder.Code.Add((byte)op);
            builder.Code.AddRange(new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) });
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitI8", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            int op = (int)args[1]!;
            long value = (long)args[2]!;
            builder.Code.Add((byte)op);
            for (int i = 0; i < 8; i++) { builder.Code.Add((byte)(value >> (i * 8))); }
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitR8", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            int op = (int)args[1]!;
            long bits = BitConverter.DoubleToInt64Bits((double)args[2]!);
            builder.Code.Add((byte)op);
            for (int i = 0; i < 8; i++) { builder.Code.Add((byte)(bits >> (i * 8))); }
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitString", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            var value = (string)args[2]!;
            int index = builder.Strings.Count;
            builder.Strings.Add(value);
            builder.Code.AddRange(new[] { (byte)index, (byte)(index >> 8), (byte)(index >> 16), (byte)(index >> 24) });
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitMethodRef", 5, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            string className = (string)args[2]!;
            string methodName = (string)args[3]!;
            int index = builder.MethodRefs.Count;
            var paramIndices = new List<int>();
            if (args[4] is HelixArray parameter)
            {
                foreach (var p in parameter.Data)
                {
                    string name = (string)p!;
                    paramIndices.Add(builder.TypeRefs.Count);
                    builder.TypeRefs.Add(name);
                }
            }
            builder.MethodRefs.Add(new MethodRefEntry
            {
                TypeRefIndex = builder.TypeRefs.Count,
                Name = methodName,
                ParamTypeRefIndices = paramIndices.ToArray(),
            });
            builder.TypeRefs.Add(className);
            // Der Typ-Index der Klasse ist der LETZTE Eintrag.
            builder.MethodRefs[index] = new MethodRefEntry
            {
                TypeRefIndex = builder.TypeRefs.Count - 1,
                Name = methodName,
                ParamTypeRefIndices = paramIndices.ToArray(),
            };
            builder.Code.AddRange(new[] { (byte)index, (byte)(index >> 8), (byte)(index >> 16), (byte)(index >> 24) });
            return index;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitFieldRef", 4, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            string className = (string)args[2]!;
            string feldName = (string)args[3]!;
            int typeIndex = builder.TypeRefs.Count;
            builder.TypeRefs.Add(className);
            int index = builder.FieldRefs.Count;
            builder.FieldRefs.Add(new FieldRefEntry { TypeRefIndex = typeIndex, Name = feldName });
            builder.Code.AddRange(new[] { (byte)index, (byte)(index >> 8), (byte)(index >> 16), (byte)(index >> 24) });
            return index;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitTypeRef", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            string typName = (string)args[2]!;
            int index = builder.TypeRefs.Count;
            builder.TypeRefs.Add(typName);
            builder.Code.AddRange(new[] { (byte)index, (byte)(index >> 8), (byte)(index >> 16), (byte)(index >> 24) });
            return index;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::NewLabel", 1, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            return builder.NextLabel++;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::MarkLabel", 2, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.LabelOffsets[(int)args[1]!] = builder.Code.Count;
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::EmitBranch", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            builder.Code.Add((byte)(int)args[1]!);
            int label = (int)args[2]!;
            builder.Pending.Add((builder.Code.Count, label));
            builder.Code.AddRange(new byte[] { 0, 0, 0, 0 });
            return null;
        });
        registry.Register("System.Reflection.Emit.DynamicMethodBuilder::CreateDelegate", 3, (machine, args) =>
        {
            var builder = machine.MethodBuilders[(int)args[0]!];
            string delegateTypeName = (string)args[1]!;
            var target = args[2];

            // Sprung-Platzhalter auflösen.
            foreach (var (position, label) in builder.Pending)
            {
                var offset = builder.LabelOffsets[label];
                builder.Code[position] = (byte)offset;
                builder.Code[position + 1] = (byte)(offset >> 8);
                builder.Code[position + 2] = (byte)(offset >> 16);
                builder.Code[position + 3] = (byte)(offset >> 24);
            }

            var delegateType = machine.Archives.FindType(delegateTypeName)
                ?? throw new HelixRuntimeException($"CreateDelegate: Delegattyp '{delegateTypeName}' nicht gefunden.");
            var invoke = delegateType.Methods.FirstOrDefault(m => m.Name == ".invoke")
                ?? throw new HelixRuntimeException($"CreateDelegate: '{delegateTypeName}' hat keine invoke-Signatur.");

            // Pro Builder ein synthetischer Typ (lokale Referenz-Tabellen).
            var typ = machine.Archives.EnsureSyntheticType("System.Reflection.Emit.CompiledCode_" + (int)args[0]!);
            typ.Strings = builder.Strings.ToArray();
            typ.TypeRefs = builder.TypeRefs.ToArray();
            typ.MethodRefTable = builder.MethodRefs;
            typ.FieldRefTable = builder.FieldRefs;

            var method = new RuntimeMethod(
                builder.Name, invoke.ReturnTypeRef, invoke.ParamTypeRefs, MemberFlags.Public,
                typ, localCount: 0, maxStack: 256, code: builder.Code.ToArray(),
                exceptions: new List<ExceptionTableEntry>(), lines: new List<DebugLineEntry>(),
                localNames: new List<LocalNameEntry>(), sourceFiles: new List<string>());
            return new HelixDelegate(target, method);
        });

        // ---- System.Math (Gleitkomma – rohe VM-Fähigkeiten) --------
        registry.Register("System.Math::Sqrt", 1, (_, args) => Math.Sqrt(AsDoubleArg(args[0])));
        registry.Register("System.Math::Pow", 2, (_, args) =>
            Math.Pow(AsDoubleArg(args[0]), AsDoubleArg(args[1])));

        // ---- System.Double (rohe VM-Fähigkeiten) --------
        registry.Register("System.Double::ToString", 1, (_, args) =>
            vm.ToDisplayString(args[0]));
        registry.Register("System.Int64::ToString", 1, (_, args) =>
            vm.ToDisplayString(args[0]));
        registry.Register("System.Int64::Parse", 1, (machine, args) =>
        {
            string text = (string)args[0]!;
            if (long.TryParse(text, out long value)) return value;
            throw machine.CreateIntrinsicThrow("System.FormatException",
                $"Die Zeichenkette '{text}' ist keine gültige Zahl.");
        });
        registry.Register("System.Byte::ToString", 1, (_, args) =>
            vm.ToDisplayString(args[0]));

        // ---- System.DateTime / TimeOnly / DateOnly --------------------------
        registry.Register("System.DateTime::GetNowTicks", 0, (_, _) =>
            System.DateTime.UtcNow.Ticks);
        registry.Register("System.DateTime::FormatTicks", 2, (machine, args) =>
        {
            try
            {
                long ticks = (long)args[0]!;
                string format = (string)args[1]!;
                return new System.DateTime(ticks).ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.FormatException", ex.Message); }
        });
        registry.Register("System.TimeOnly::GetNowTicks", 0, (_, _) =>
            System.DateTime.UtcNow.Ticks);
        registry.Register("System.TimeOnly::FormatTicks", 2, (machine, args) =>
        {
            try
            {
                long ticks = (long)args[0]!;
                string format = (string)args[1]!;
                return new System.DateTime(ticks).ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.FormatException", ex.Message); }
        });
        registry.Register("System.DateOnly::GetNowTicks", 0, (_, _) =>
            System.DateTime.UtcNow.Ticks);
        registry.Register("System.DateOnly::FormatTicks", 2, (machine, args) =>
        {
            try
            {
                long ticks = (long)args[0]!;
                string format = (string)args[1]!;
                return new System.DateTime(ticks).ToString(format, System.Globalization.CultureInfo.InvariantCulture);
            }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.FormatException", ex.Message); }
        });
        registry.Register("System.Boolean::Parse", 1, (machine, args) =>
        {
            string text = (string)args[0]!;
            if (text == "true") return true;
            if (text == "false") return false;
            throw machine.CreateIntrinsicThrow("System.FormatException",
                $"Die Zeichenkette '{text}' ist kein gültiger Boolean-Wert.");
        });
        registry.Register("System.Double::Parse", 1, (machine, args) =>
        {
            string text = (string)args[0]!;
            if (double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double value))
                return value;
            throw machine.CreateIntrinsicThrow("System.FormatException",
                $"Die Zeichenkette '{text}' ist keine gültige Zahl.");
        });

        // ---- System.Char (Zeichenklassen – rohe VM-Fähigkeiten) --------

        // ---- System.String (Empfänger ist jeweils das erste Argument) --------
        registry.Register("System.String::get_Length", 1, (_, args) => ((string)args[0]!).Length);
        registry.Register("System.String::get_Item", 2, (machine, args) =>
        {
            // Zeichenweiser Zugriff: s[index] -> char (Indexer-Konvention: get_Item).
            string text = (string)args[0]!;
            int index = (int)args[1]!;
            if (index < 0 || index >= text.Length)
            {
                throw machine.CreateIntrinsicThrow("System.IndexOutOfRangeException",
                    $"Der Index {index} liegt außerhalb der Zeichenkette (0 bis {text.Length - 1}).");
            }
            return text[index];
        });
        registry.Register("System.String::Substring", 2, (machine, args) =>
        {
            string text = (string)args[0]!;
            try
            {
                return args.Length == 2
                    ? text.Substring((int)args[1]!)
                    : text.Substring((int)args[1]!, (int)args[2]!);
            }
            catch (ArgumentOutOfRangeException)
            {
                throw machine.CreateIntrinsicThrow("System.IndexOutOfRangeException",
                    "Der angegebene Bereich liegt außerhalb der Zeichenkette.");
            }
        });

        // ---- System.Net.Socket (TCP-Sockets über Handles) -------------------
        // Socket-Instanz -> Handle (Feld 0) -> offener TCP-Socket. Rohe
        // VM-Fähigkeiten: Verbinden/Lauschen/Accept/Senden/Empfangen — das
        // Protokoll (HTTP) liegt in der BCL (System.Net.Http).

        static System.Net.Sockets.Socket SocketOf(VirtualMachine machine, object? value)
        {
            if (value is HelixInstance instance && instance.Fields.Length > 0 && instance.Fields[0] is int handle)
            {
                return machine.GetSocket(handle);
            }
            throw new HelixRuntimeException("Socket-Objekt ohne gültiges Handle.");
        }

        // DualMode: verbindet/bindet je nach Auflösung über IPv4 oder IPv6
        // ("localhost" löst je nach System auf ::1 oder 127.0.0.1).
        static System.Net.Sockets.Socket CreateTcpSocket()
        {
            try
            {
                var socket = new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.InterNetworkV6,
                    System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
                socket.DualMode = true;
                return socket;
            }
            catch (System.Net.Sockets.SocketException)
            {
                // IPv6 nicht verfügbar: IPv4.
                return new System.Net.Sockets.Socket(
                    System.Net.Sockets.AddressFamily.InterNetwork,
                    System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
            }
        }

        registry.Register("System.Net.Socket::Connect", 2, (machine, args) =>
        {
            string host = (string)args[0]!;
            int port = (int)args[1]!;
            try
            {
                var socket = CreateTcpSocket();
                socket.Connect(host, port);
                return machine.CreateInstanceWithFields("System.Net.Socket", machine.RegisterSocket(socket));
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException",
                    $"Verbindung zu '{host}:{port}' fehlgeschlagen: {ex.Message}");
            }
        });

        registry.Register("System.Net.Socket::Listen", 1, (machine, args) =>
        {
            int port = (int)args[0]!;
            try
            {
                var socket = CreateTcpSocket();
                socket.Bind(new System.Net.IPEndPoint(
                    socket.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
                        ? System.Net.IPAddress.IPv6Any : System.Net.IPAddress.Any, port));
                socket.Listen(16);
                return machine.CreateInstanceWithFields("System.Net.Socket", machine.RegisterSocket(socket));
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException",
                    $"Lauschen auf Port {port} fehlgeschlagen: {ex.Message}");
            }
        });

        registry.Register("System.Net.Socket::LocalPort", 1, (machine, args) =>
        {
            var socket = SocketOf(machine, args[0]);
            try
            {
                return socket.LocalEndPoint is System.Net.IPEndPoint ende ? ende.Port : 0;
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException", ex.Message);
            }
        });

        registry.Register("System.Net.Socket::Accept", 1, (machine, args) =>
        {
            var socket = SocketOf(machine, args[0]);
            try
            {
                var verbunden = socket.Accept();
                return machine.CreateInstanceWithFields("System.Net.Socket", machine.RegisterSocket(verbunden));
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException",
                    "Warten auf eine Verbindung fehlgeschlagen: " + ex.Message);
            }
        });

        registry.Register("System.Net.Socket::Send", 4, (machine, args) =>
        {
            var socket = SocketOf(machine, args[0]);
            var buffer = (HelixArray)args[1]!;   // HCS byte[] = HelixArray (geboxte ints)
            int offset = (int)args[2]!;
            int count = (int)args[3]!;
            try
            {
                var temp = new byte[count];
                for (int i = 0; i < count; i++) temp[i] = (byte)(int)buffer.Data[offset + i]!;
                return socket.Send(temp, 0, count, System.Net.Sockets.SocketFlags.None);
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException", "Senden fehlgeschlagen: " + ex.Message);
            }
        });

        registry.Register("System.Net.Socket::Receive", 4, (machine, args) =>
        {
            var socket = SocketOf(machine, args[0]);
            var buffer = (HelixArray)args[1]!;
            int offset = (int)args[2]!;
            int count = (int)args[3]!;
            try
            {
                var temp = new byte[count];
                int read = socket.Receive(temp, 0, count, System.Net.Sockets.SocketFlags.None);
                for (int i = 0; i < read; i++) buffer.Data[offset + i] = (int)temp[i];
                return read;
            }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException", "Empfangen fehlgeschlagen: " + ex.Message);
            }
        });

        registry.Register("System.Net.Socket::SetReceiveTimeout", 2, (machine, args) =>
        {
            var socket = SocketOf(machine, args[0]);
            int milliseconds = (int)args[1]!;
            try { socket.ReceiveTimeout = milliseconds; }
            catch (Exception ex)
            {
                throw machine.CreateIntrinsicThrow("System.SocketException", ex.Message);
            }
            return IntrinsicRegistry.VoidResult;
        });

        registry.Register("System.Net.Socket::Close", 1, (machine, args) =>
        {
            int handle = HandleOf(args[0]);
            try { machine.GetSocket(handle).Dispose(); }
            catch (HelixRuntimeException) { /* bereits geschlossen — kein Fehler */ }
            machine.ReleaseSocket(handle);
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.Linq.Generators (yield über eingefrorene Frames) --------
        // Der Iterator-Aufruf verpackt (Methode + Argumente) — Start friert
        // einen frischen Frame ein, Resume setzt ihn fort bis zum nächsten
        // yield (Wert -> Fields[1]) oder bis zum Ende (false).
        registry.Register("System.Linq.Generators::Start", 1, (machine, args) =>
        {
            var sequence = args[0] as HelixInstance
                ?? throw new HelixRuntimeException("Start braucht eine YieldSequence-Instanz.");
            if (sequence.Fields.Length == 0 || sequence.Fields[0] is not int stateHandle)
                throw new HelixRuntimeException("YieldSequence ohne gültigen Zustands-Handle.");
            var state = machine.GetGeneratorState(stateHandle);
            var frame = new Frame(state.Method, state.Args);
            return machine.ParkGenerator(frame);
        });

        registry.Register("System.Linq.Generators::Resume", 1, (machine, args) =>
        {
            var instance = args[0] as HelixInstance
                ?? throw new HelixRuntimeException("Resume braucht eine YieldEnumerator-Instanz.");
            return machine.ResumeGenerator(instance);
        });
    }

    /// <summary>Promotiert int/char/double zu double (für die Math-Funktionen).</summary>
    private static double AsDoubleArg(object? value) => value switch
    {
        double d => d,
        int i => i,
        char c => c,
        _ => 0,
    };

    // ---- System.Activator: Instanzen zur Laufzeit ------------------------

    /// <summary>
    /// Erzeugt eine Instanz zur Laufzeit: Typ auflösen, den Konstruktor
    /// mit passender Signatur suchen (erste Überladung, deren Parameter
    /// alle Argumente annehmen), Argumente wandeln, Konstruktor ausführen.
    /// </summary>
    private static object? CreateInstanceInternal(VirtualMachine machine, string typeName, object?[] arguments)
    {
        var type = machine.Archives.FindType(typeName);
        if (type is null)
        {
            throw machine.CreateIntrinsicThrow("System.InvalidOperationException",
                $"Der Typ '{typeName}' wurde nicht gefunden.");
        }

        var candidates = type.Methods
            .Where(m => m.Name == ".ctor" && m.ParamTypeRefs.Length == arguments.Length)
            .ToList();
        if (candidates.Count == 0)
        {
            throw machine.CreateIntrinsicThrow("System.MissingMethodException",
                $"Kein Konstruktor von '{typeName}' mit {arguments.Length} Argument(en) gefunden.");
        }

        RuntimeMethod? constructor = null;
        object?[]? converted = null;
        foreach (var candidate in candidates)
        {
            try
            {
                var values = new object?[arguments.Length];
                for (int i = 0; i < arguments.Length; i++)
                {
                    values[i] = ConvertArgument(machine, arguments[i], candidate.ParamTypeRefs[i], typeName, i);
                }
                constructor = candidate;
                converted = values;
                break;
            }
            catch (IntrinsicThrowSignal)
            {
                // Nächster Konstruktor-Kandidat.
            }
        }
        if (constructor is null || converted is null)
        {
            throw machine.CreateIntrinsicThrow("System.MissingMethodException",
                $"Kein Konstruktor von '{typeName}' passt zu den angegebenen Argumenten.");
        }

        type.EnsureInitialized(machine);
        var instance = machine.Heap.Allocate(type);
        var fullArgs = new object?[converted.Length + 1];
        fullArgs[0] = instance;
        Array.Copy(converted, 0, fullArgs, 1, converted.Length);
        machine.ExecuteMethod(constructor, fullArgs);
        return instance;
    }

    /// <summary>
    /// Wandelt ein Boxed Argument auf den Parameter-Typ des Konstruktors:
    /// genaue Primitive plus die impliziten numerischen Erweiterungen
    /// (byte/char -> int -> long -> double), "object" nimmt alles an,
    /// Referenz-Typen über Klassenhierarchie und Interfaces.
    /// </summary>
    private static object? ConvertArgument(VirtualMachine machine, object? value, string typeRef, string typeName, int index)
    {
        if (value is null)
        {
            if (typeRef is "int" or "long" or "double" or "bool" or "char" or "byte")
            {
                throw machine.CreateIntrinsicThrow("System.ArgumentException",
                    $"Argument {index} ist null, der Konstruktor von '{typeName}' erwartet '{typeRef}'.");
            }
            return null;
        }
        switch (typeRef)
        {
            case "int":
                if (value is int) return value;
                if (value is byte b) return (int)b;
                if (value is char c) return (int)c;
                break;
            case "long":
                if (value is long) return value;
                if (value is int i) return (long)i;
                if (value is byte b2) return (long)b2;
                break;
            case "double":
                if (value is double) return value;
                if (value is int i2) return (double)i2;
                if (value is long l) return (double)l;
                if (value is byte b3) return (double)b3;
                break;
            case "byte":
                if (value is byte) return value;
                break;
            case "bool":
                if (value is bool) return value;
                break;
            case "char":
                if (value is char) return value;
                break;
            case "string":
                if (value is string) return value;
                break;
            case "object":
            case "System.Object":
                return value;
            default:
                if (value is HelixInstance instance && IsInstanceOfType(instance.Type, typeRef, machine)) return value;
                break;
        }
        throw machine.CreateIntrinsicThrow("System.ArgumentException",
            $"Argument {index} passt nicht zum Parameter-Typ '{typeRef}' des Konstruktors von '{typeName}'.");
    }

    /// <summary>Prüft die Klassenhierarchie (Basis-Kette) und die Interfaces einer Instanz gegen den Ziel-Typnamen.</summary>
    private static bool IsInstanceOfType(RuntimeType type, string typeRef, VirtualMachine machine)
    {
        var target = machine.Archives.FindType(typeRef);
        if (target is null) return false;
        for (var t = type; t is not null; t = t.Base)
        {
            if (t == target) return true;
            if (t.Interfaces.Contains(target)) return true;
        }
        return false;
    }

    // Der gemeinsame Zufallsgenerator (für alle HCS-Programme).
    private static readonly Random _random = new();
}
