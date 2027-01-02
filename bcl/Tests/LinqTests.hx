// Unit-Tests für System.Linq.EnumerableExtensions — Where/Select/Sortier-
// und Mengen-Operationen auf jedem IEnumerable<T>.
using System;
using System.Collections;
using System.Linq;
using System.UnitTest;

public class LinqTests
{
    private static List<int> OneToTen()
    {
        List<int> numbers = new List<int>();
        for (int i = 1; i <= 10; i++) { numbers.Add(i); }
        return numbers;
    }

    test public static void WhereSelectChain()
    {
        var evenNumbers = OneToTen().Where(n => n % 2 == 0).Select<int>(n => n * 10).ToList();
        Assert.Equal(5, evenNumbers.Count);
        Assert.Equal(20, evenNumbers[0]);
        Assert.Equal(100, evenNumbers[4]);
    }

    test public static void FirstLastAndDefaults()
    {
        List<int> numbers = OneToTen();
        Assert.Equal(1, numbers.First());
        Assert.Equal(10, numbers.Last());
        Assert.Equal(3, numbers.First(n => n > 2));
        Assert.Throws(() => numbers.First(n => n > 100));
        Assert.Throws(() => new List<int>().First());

        // FirstOrDefault auf einer leeren Sequenz liefert den Typ-Default —
        // bei Referenz-Typen null.
        List<string> words = new List<string>();
        Assert.True(words.FirstOrDefault() == null);
        Assert.True(words.FirstOrDefault(w => w.Length > 0) == null);
    }

    test public static void CountAnyAllContains()
    {
        List<int> numbers = OneToTen();
        Assert.Equal(10, numbers.Count());
        Assert.Equal(5, numbers.Count(n => n % 2 == 0));
        Assert.True(numbers.Any());
        Assert.True(numbers.Any(n => n == 7));
        Assert.False(new List<int>().Any());
        Assert.False(numbers.All(n => n % 2 == 0));
        Assert.True(numbers.All(n => n > 0));
        Assert.True(numbers.Contains(4));
        Assert.False(numbers.Contains(11));
    }

    test public static void ToListAndToArray()
    {
        List<int> numbers = OneToTen();
        int[] alsArray = numbers.Where(n => n > 8).ToArray();
        AssertCollection.Equal(new int[] { 9, 10 }, alsArray);
        List<int> alsListe = numbers.Where(n => n < 3).ToList();
        Assert.Equal(2, alsListe.Count);
    }

    test public static void OrderByThenByIsStable()
    {
        List<string> names = new List<string>();
        names.Add("bbb");
        names.Add("aa");
        names.Add("cc");
        names.Add("a");
        var sorted = names.OrderBy(n => n.Length).ThenBy(n => n).ToList();
        AssertCollection.Equal(new string[] { "a", "aa", "cc", "bbb" }, sorted.ToArray());
    }

    test public static void OrderByWithDoubleKey()
    {
        var sorted = OneToTen().OrderBy(n => n * 1.0).ToList();
        Assert.Equal(1, sorted[0]);
        Assert.Equal(10, sorted[9]);
    }

    test public static void ConcatKeepsDuplicates()
    {
        List<int> first = new List<int>();
        first.Add(1); first.Add(2); first.Add(3);
        List<int> second = new List<int>();
        second.Add(3); second.Add(4);
        AssertCollection.Equal(new int[] { 1, 2, 3, 3, 4 }, first.Concat(second).ToArray());
    }

    test public static void UnionExceptZipAndDistinct()
    {
        List<int> first = new List<int>();
        first.Add(1); first.Add(2); first.Add(3); first.Add(4);
        List<int> second = new List<int>();
        second.Add(3); second.Add(4); second.Add(5); second.Add(6);

        AssertCollection.Equal(new int[] { 1, 2, 3, 4, 5, 6 }, first.Union(second).ToArray());
        AssertCollection.Equal(new int[] { 1, 2 }, first.Except(second).ToArray());
        AssertCollection.Equal(new int[] { 3, 8, 15, 24 }, first.Zip<int, int>(second, (x, y) => x * y).ToArray());

        List<int> duplicates = new List<int>();
        duplicates.Add(1); duplicates.Add(2); duplicates.Add(2); duplicates.Add(3); duplicates.Add(3); duplicates.Add(3);
        AssertCollection.Equal(new int[] { 1, 2, 3 }, duplicates.Distinct().ToArray());
    }

    test public static void ReverseList()
    {
        AssertCollection.Equal(new int[] { 3, 2, 1 }, OneToTen().Where(n => n < 4).Reverse().ToArray());
    }

    test public static void TakeAndSkipAreLazy()
    {
        // Take/Skip sind Iterator-Methoden — über einen Generator bewiesen,
        // der jeden Zug in einem statischen Zähler mitprotokolliert.
        GeneratorBeweis.produced = 0;
        var first = GeneratorBeweis.NumbersFrom(1).Take(3).ToList();
        AssertCollection.Equal(new int[] { 1, 2, 3 }, first.ToArray());
        // 3 Werte + 1 End-Prüfung (ToList zieht bis zur Erschöpfung).
        Assert.Equal(4, GeneratorBeweis.produced);

        GeneratorBeweis.produced = 0;
        var rest = GeneratorBeweis.NumbersFrom(1).Skip(98).ToList();
        Assert.Equal(2, rest.Count);
        Assert.Equal(100, GeneratorBeweis.produced);
    }

    test public static void ChainedOperationsRunInOnePass()
    {
        GeneratorBeweis.produced = 0;
        var matches = GeneratorBeweis.NumbersFrom(1)
            .Where(n => n % 2 == 0)
            .Select<int>(n => n * n)
            .Take(3)
            .ToList();
        AssertCollection.Equal(new int[] { 4, 16, 36 }, matches.ToArray());
        // Ein Durchlauf: die Kette zieht nur, was sie braucht (kein blindes
        // Materialisieren — über den unbegrenzten Generator bewiesen, denn
        // der Laufschaft endet überhaupt erst).
        Assert.True(GeneratorBeweis.produced <= 12);
    }
}

/// Fixture für Lazy-Beweise: ein unbegrenzter Generator, der protokolliert,
/// wie viele Werte tatsächlich gezogen wurden.
public class GeneratorBeweis
{
    public static int produced;

    public static IEnumerable<int> NumbersFrom(int start)
    {
        int value = start;
        while (true)
        {
            produced = produced + 1;
            yield return value;
            value = value + 1;
        }
    }

    public static IEnumerable<int> UptoExclusive(int start, int stop)
    {
        int value = start;
        while (true)
        {
            if (value >= stop) { yield break; }
            yield return value;
            value = value + 1;
        }
    }
}
