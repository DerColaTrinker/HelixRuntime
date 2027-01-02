// Unit-Tests für yield-Iteratoren: eingefrorene VM-Frames, Lazy-Evaluation
// und Wiederaufsetzen an derselben Stelle.
using System;
using System.Collections;
using System.Linq;
using System.UnitTest;

/// Fixture: Generatoren für die yield-Tests.
public class GeneratorFixtures
{
    public static IEnumerable<int> Squares(int maximum)
    {
        for (int i = 1; i <= maximum; i++)
        {
            yield return i * i;
        }
    }

    public static IEnumerable<string> SquareLines(int maximum)
    {
        // Ein Generator, der einen anderen Generator konsumiert.
        foreach (int q in Squares(maximum))
        {
            yield return "q=" + q;
        }
    }
}

/// Fixture: ein Instanz-Generator, der ein this-Feld über mehrere
/// Wiederaufsetzungen hinweg liest.
public class InstanzGenerator
{
    public int factor;

    public IEnumerable<int> Multiples(int count)
    {
        for (int i = 1; i <= count; i++)
        {
            yield return i * this.factor;
        }
    }
}

public class YieldTests
{
    test public static void GeneratorYieldsAllValues()
    {
        AssertCollection.Equal(new int[] { 1, 4, 9, 16, 25 }, GeneratorFixtures.Squares(5).ToList().ToArray());
    }

    test public static void GeneratorBodyDoesNotRunOnCall()
    {
        // Lazy: beim Aufruf passiert noch nichts — erst die Iteration
        // führt den Rumpf aus (hier über den Zähler bewiesen).
        GeneratorBeweis.produced = 0;
        IEnumerable<int> sequence = GeneratorBeweis.NumbersFrom(1);
        Assert.Equal(0, GeneratorBeweis.produced);
        Assert.Equal(1, sequence.First());
        Assert.Equal(1, GeneratorBeweis.produced);
    }

    test public static void YieldBreakStopsEarly()
    {
        var values = GeneratorBeweis.UptoExclusive(2, 5).ToList();
        Assert.Equal(3, values.Count);
        Assert.Equal(2, values[0]);
        Assert.Equal(4, values[2]);
    }

    test public static void ChainedGeneratorConsumesAnother()
    {
        var lines = GeneratorFixtures.SquareLines(3).ToList();
        Assert.Equal(3, lines.Count);
        Assert.Equal("q=1", lines[0]);
        Assert.Equal("q=9", lines[2]);
    }

    test public static void ForeachBreakStopsPulling()
    {
        GeneratorBeweis.produced = 0;
        int sum = 0;
        foreach (int value in GeneratorBeweis.NumbersFrom(1))
        {
            if (value > 3) { break; }
            sum = sum + value;
        }
        Assert.Equal(6, sum);
        // Genau 4 Werte wurden gezogen, dann brach die Schleife ab.
        Assert.Equal(4, GeneratorBeweis.produced);
    }

    test public static void FrozenFrameReadsInstanceFieldFresh()
    {
        // Der eingefrorene Frame parkt mit this — ein geändertes Instanz-
        // Feld ist bei der Wiederaufnahme sichtbar.
        var generator = new InstanzGenerator();
        generator.factor = 3;
        var enumerator = generator.Multiples(3).GetEnumerator();
        enumerator.MoveNext();
        int first = enumerator.Current;
        generator.factor = 10;
        enumerator.MoveNext();
        int second = enumerator.Current;
        enumerator.MoveNext();
        int third = enumerator.Current;
        Assert.Equal(3, first);
        Assert.Equal(20, second);
        Assert.Equal(30, third);
    }

    test public static void LocalVariablesSurviveAcrossYields()
    {
        // Lokale des Iterator-Rumpfs leben zwischen zwei Werten weiter.
        GeneratorBeweis.produced = 0;
        var values = GeneratorBeweis.UptoExclusive(10, 13).ToList();
        AssertCollection.Equal(new int[] { 10, 11, 12 }, values.ToArray());
    }
}
