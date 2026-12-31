namespace Helix.Runtime;

/// <summary>
/// Die Intrinsics: die rohen Fähigkeiten der Runtime, die die
/// Basisklassenbibliothek über externe Methoden aufruft.
///
/// Bewusst MINIMAL gehalten – alles, was sich in HCS ausdrücken lässt, steht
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
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
        });
        registry.Register("System.IO.File::WriteAllText", 2, (machine, args) =>
        {
            try { System.IO.File.WriteAllText((string)args[0]!, (string)args[1]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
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
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
        });
        registry.Register("System.IO.File::Exists", 1, (_, args) =>
            System.IO.File.Exists((string)args[0]!));
        registry.Register("System.IO.File::Delete", 1, (machine, args) =>
        {
            try { System.IO.File.Delete((string)args[0]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
            return IntrinsicRegistry.VoidResult;
        });

        // ---- System.IO.Directory ------------------------------------------------
        registry.Register("System.IO.Directory::Exists", 1, (_, args) =>
            System.IO.Directory.Exists((string)args[0]!));
        registry.Register("System.IO.Directory::CreateDirectory", 1, (machine, args) =>
        {
            try { System.IO.Directory.CreateDirectory((string)args[0]!); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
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
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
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
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
        });
        registry.Register("System.IO.Directory::Delete", 1, (machine, args) =>
        {
            try { System.IO.Directory.Delete((string)args[0]!, recursive: true); }
            catch (Exception ex) { throw machine.CreateIntrinsicThrow("System.IO.IOException", ex.Message); }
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

        // ---- System.Delegate (Basisklasse aller Delegat-Typen) ------------
        registry.Register("System.Delegate::GetName", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate delegat)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "GetName kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return delegat.Method.Name;
        });
        registry.Register("System.Delegate::GetTarget", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate delegat)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "GetTarget kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return delegat.Target;
        });
        registry.Register("System.Delegate::ToString", 1, (machine, args) =>
        {
            if (args[0] is not HelixDelegate delegat)
            {
                throw machine.CreateIntrinsicThrow("System.InvalidCastException",
                    "ToString kann nur auf Delegat-Werten aufgerufen werden.");
            }
            return "delegate: " + delegat.Method.Name;
        });

        // ---- System.Int32 ------------------------------------------------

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
    }

    /// <summary>Promotiert int/char/double zu double (für die Math-Funktionen).</summary>
    private static double AsDoubleArg(object? value) => value switch
    {
        double d => d,
        int i => i,
        char c => c,
        _ => 0,
    };

    // Der gemeinsame Zufallsgenerator (für alle HCS-Programme).
    private static readonly Random _random = new();
}
