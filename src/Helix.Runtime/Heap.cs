namespace Helix.Runtime;

/// <summary>
/// Der Heap verwaltet alle Helix-Objekte (Instanzen und Arrays) und
/// implementiert die Mark-and-Sweep-Garbage-Collection:
///
///   Mark-Phase: Von den Roots aus (Frames, statische Felder, Temp-Roots)
///   werden alle erreichbaren Objekte iterativ markiert.
///   Sweep-Phase: Alle unmarkierten Objekte werden aus der Liste entfernt.
///
/// Ausgelöst wird die Sammlung durch einen Schwellwert (Anzahl Objekte) oder
/// explizit über System.GC.Collect(). Stop-the-world: Während der Sammlung
/// läuft der Interpreter nicht.
/// </summary>
public sealed class Heap
{
    private readonly List<HelixObject> _objects = new();

    /// <summary>Roots-Lieferant (von der VM gesetzt): alle aktuell erreichbaren Objekte.</summary>
    private Func<IEnumerable<object?>> _rootsProvider = () => Enumerable.Empty<object?>();

    /// <summary>Anzahl aktuell verwalteter Objekte.</summary>
    public int LiveObjectCount => _objects.Count;

    /// <summary>Wie oft wurde bisher eine Collection durchgeführt?</summary>
    public long CollectionCount { get; private set; }

    /// <summary>Insgesamt allozierte Objekte (für Statistiken).</summary>
    public long TotalAllocations { get; private set; }

    /// <summary>Objektanzahl, ab der eine automatische Collection ausgelöst wird.</summary>
    public int GcThreshold { get; set; } = 4096;

    public void SetRootsProvider(Func<IEnumerable<object?>> provider) => _rootsProvider = provider;

    /// <summary>Erzeugt eine neue Klasseninstanz mit Standard-Feldern (null/0).</summary>
    public HelixInstance Allocate(RuntimeType type)
    {
        MaybeCollect();
        var instance = new HelixInstance(type, new object?[type.InstanceFieldCount]);
        // Primitive-Felder defaulten zu 0/false (wie in .NET) — über die
        // Basiskette hinweg (geerbte Felder nutzen die Slots der Basis).
        for (var t = type; t != null; t = t.Base)
        {
            foreach (var feld in t.Fields)
            {
                if (feld.IsStatic || feld.Slot >= instance.Fields.Length) continue;
                var defaultValue = RuntimeType.DefaultValueFor(feld.TypeRef);
                if (defaultValue != null) instance.Fields[feld.Slot] = defaultValue;
            }
        }
        _objects.Add(instance);
        TotalAllocations++;
        return instance;
    }

    /// <summary>Erzeugt ein neues Array.</summary>
    public HelixArray AllocateArray(string elementTypeRef, int length)
    {
        MaybeCollect();
        var array = new HelixArray(elementTypeRef, new object?[length]);
        // Primitive Elemente defaulten zu 0/false (wie in .NET) — aber nur
        // bei KONKRETEN Element-Typen; Typ-Parameter ("T") sind typgelöscht
        // und bleiben null.
        var defaultValue = RuntimeType.DefaultValueFor(elementTypeRef);
        if (defaultValue != null)
        {
            for (int i = 0; i < length; i++) { array.Data[i] = defaultValue; }
        }
        _objects.Add(array);
        TotalAllocations++;
        return array;
    }

    /// <summary>Löst bei Überschreiten des Schwellwerts eine Collection aus.</summary>
    private void MaybeCollect()
    {
        if (_objects.Count >= GcThreshold)
        {
            Collect();
        }
    }

    /// <summary>Führt eine vollständige Mark-and-Sweep-Collection durch.</summary>
    public void Collect()
    {
        CollectionCount++;

        // ---- Mark-Phase (iterativ, damit tiefe Objektgraphen den Aufrufstapel
        //      der .NET-Runtime nicht sprengen) ----
        var worklist = new List<HelixObject>();
        foreach (var root in _rootsProvider())
        {
            Mark(root, worklist);
        }
        while (worklist.Count > 0)
        {
            var current = worklist[^1];
            worklist.RemoveAt(worklist.Count - 1);

            if (current is HelixInstance instance)
            {
                foreach (var field in instance.Fields) Mark(field, worklist);
            }
            else if (current is HelixArray array)
            {
                foreach (var element in array.Data) Mark(element, worklist);
            }
            else if (current is HelixDelegate del)
            {
                Mark(del.Target, worklist); // Empfänger am Leben halten
            }
        }

        // ---- Sweep-Phase ----
        _objects.RemoveAll(o => !o.Marked);
        foreach (var obj in _objects)
        {
            obj.Marked = false; // für die nächste Runde zurücksetzen
        }
    }

    private void Mark(object? obj, List<HelixObject> worklist)
    {
        if (obj is not HelixObject helixObject || helixObject.Marked) return;
        helixObject.Marked = true;
        worklist.Add(helixObject);
    }
}
