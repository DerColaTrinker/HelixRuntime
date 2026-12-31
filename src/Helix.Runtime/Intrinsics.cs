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
            if (args[0] is not HelixInstance instance)
            {
                throw machine.CreateIntrinsicThrow("System.NullReferenceException",
                    "GetType kann nicht auf null aufgerufen werden.");
            }
            return machine.CreateTypeInstance(instance.Type);
        });

        // ---- System.Int32 ------------------------------------------------
        registry.Register("System.Int32::ToString", 1, (_, args) =>
            vm.ToDisplayString(args[0]));

        // ---- System.String (Empfänger ist jeweils das erste Argument) --------
        registry.Register("System.String::get_Length", 1, (_, args) => ((string)args[0]!).Length);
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
        registry.Register("System.String::ToUpper", 1, (_, args) => ((string)args[0]!).ToUpperInvariant());
        registry.Register("System.String::ToLower", 1, (_, args) => ((string)args[0]!).ToLowerInvariant());
        registry.Register("System.String::Contains", 2, (_, args) =>
            ((string)args[0]!).Contains((string)args[1]!, StringComparison.Ordinal));
        registry.Register("System.String::IndexOf", 2, (_, args) =>
            ((string)args[0]!).IndexOf((string)args[1]!, StringComparison.Ordinal));
        registry.Register("System.String::Replace", 3, (_, args) =>
            ((string)args[0]!).Replace((string)args[1]!, (string)args[2]!, StringComparison.Ordinal));
        registry.Register("System.String::Trim", 1, (_, args) => ((string)args[0]!).Trim());
        registry.Register("System.String::StartsWith", 2, (_, args) =>
            ((string)args[0]!).StartsWith((string)args[1]!, StringComparison.Ordinal));
        registry.Register("System.String::EndsWith", 2, (_, args) =>
            ((string)args[0]!).EndsWith((string)args[1]!, StringComparison.Ordinal));
        registry.Register("System.String::Split", 2, (_, args) =>
        {
            string[] parts = ((string)args[0]!).Split(new[] { (string)args[1]! }, StringSplitOptions.None);
            var array = vm.Heap.AllocateArray("string", parts.Length);
            for (int i = 0; i < parts.Length; i++) array.Data[i] = parts[i];
            return array;
        });
    }
}
