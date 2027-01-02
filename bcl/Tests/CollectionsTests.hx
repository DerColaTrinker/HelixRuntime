// Unit-Tests für System.Collections: List, Dictionary, Stack, Queue und
// HashSet — reine HCS-Klassen der BCL, hier direkt in HCS getestet.
// Ausführen mit:  helix test bcl/Tests
using System;
using System.Collections;
using System.Linq;
using System.UnitTest;

public class CollectionsTests
{
    test public static void ListAddCountAndIndexer()
    {
        List<int> numbers = new List<int>();
        Assert.Equal(0, numbers.Count);
        numbers.Add(10);
        numbers.Add(20);
        numbers.Add(30);
        Assert.Equal(3, numbers.Count);
        Assert.Equal(10, numbers[0]);
        Assert.Equal(30, numbers[2]);
        numbers[1] = 99;
        Assert.Equal(99, numbers[1]);
    }

    test public static void ListContainsRemoveAtAndClear()
    {
        List<string> words = new List<string>();
        words.Add("alpha");
        words.Add("beta");
        words.Add("gamma");
        Assert.True(words.Contains("beta"));
        Assert.False(words.Contains("delta"));
        words.RemoveAt(1);
        Assert.Equal(2, words.Count);
        Assert.False(words.Contains("beta"));
        Assert.Equal("gamma", words[1]);
        words.Clear();
        Assert.Equal(0, words.Count);
    }

    test public static void ListSortWithComparer()
    {
        List<string> words = new List<string>();
        words.Add("birne");
        words.Add("apfel");
        words.Add("kiwi");
        words.Sort((a, b) => a.CompareTo(b));
        Assert.Equal("apfel", words[0]);
        Assert.Equal("birne", words[1]);
        Assert.Equal("kiwi", words[2]);
    }

    test public static void ListSortByKeepsInsertOrderForEqualKeys()
    {
        // SortBy ist stabil: gleiche Schlüssel behalten ihre Einfüge-
        // Reihenfolge ("bb" vor "cc").
        List<string> words = new List<string>();
        words.Add("bb");
        words.Add("a");
        words.Add("cc");
        words.SortBy(w => w.Length);
        Assert.Equal("a", words[0]);
        Assert.Equal("bb", words[1]);
        Assert.Equal("cc", words[2]);
    }

    test public static void ListEnumerationInIndexOrder()
    {
        List<int> numbers = new List<int>();
        numbers.Add(1);
        numbers.Add(2);
        numbers.Add(3);
        int sum = 0;
        int expected = 1;
        foreach (int value in numbers)
        {
            Assert.Equal(expected, value);
            sum = sum + value;
            expected = expected + 1;
        }
        Assert.Equal(6, sum);
    }

    test public static void DictionaryAddContainsIndexerAndRemove()
    {
        Dictionary<string, int> ages = new Dictionary<string, int>();
        Assert.Equal(0, ages.Count);
        ages.Add("anna", 31);
        ages.Add("ben", 27);
        Assert.Equal(2, ages.Count);
        Assert.True(ages.ContainsKey("anna"));
        Assert.False(ages.ContainsKey("caro"));
        Assert.Equal(31, ages["anna"]);
        ages["anna"] = 32;
        Assert.Equal(32, ages["anna"]);
        ages.Remove("ben");
        Assert.Equal(1, ages.Count);
        Assert.False(ages.ContainsKey("ben"));
        ages.Clear();
        Assert.Equal(0, ages.Count);
    }

    test public static void StackIsLifo()
    {
        Stack<string> stack = new Stack<string>();
        Assert.Equal(0, stack.Count);
        stack.Push("erstes");
        stack.Push("zweites");
        stack.Push("drittes");
        Assert.Equal(3, stack.Count);
        Assert.True(stack.Contains("zweites"));
        Assert.Equal("drittes", stack.Peek());
        Assert.Equal(3, stack.Count);
        Assert.Equal("drittes", stack.Pop());
        Assert.Equal("zweites", stack.Pop());
        Assert.Equal("erstes", stack.Pop());
        Assert.Equal(0, stack.Count);
        stack.Clear();
        Assert.Equal(0, stack.Count);
    }

    test public static void StackPopOnEmptyThrows()
    {
        Stack<int> stack = new Stack<int>();
        Assert.Throws(() => stack.Pop());
        Assert.Throws(() => stack.Peek());
    }

    test public static void StackIteratesTopToBottom()
    {
        Stack<int> stack = new Stack<int>();
        stack.Push(1);
        stack.Push(2);
        stack.Push(3);
        // LIFO: der foreach läuft von oben nach unten.
        AssertCollection.Equal(new int[] { 3, 2, 1 }, stack.ToList().ToArray());
    }

    test public static void QueueIsFifo()
    {
        Queue<string> queue = new Queue<string>();
        Assert.Equal(0, queue.Count);
        queue.Enqueue("erstes");
        queue.Enqueue("zweites");
        queue.Enqueue("drittes");
        Assert.Equal(3, queue.Count);
        Assert.True(queue.Contains("zweites"));
        Assert.Equal("erstes", queue.Peek());
        Assert.Equal(3, queue.Count);
        Assert.Equal("erstes", queue.Dequeue());
        Assert.Equal("zweites", queue.Dequeue());
        Assert.Equal("drittes", queue.Dequeue());
        Assert.Equal(0, queue.Count);
        queue.Clear();
        Assert.Equal(0, queue.Count);
    }

    test public static void QueueDequeueOnEmptyThrows()
    {
        Queue<int> queue = new Queue<int>();
        Assert.Throws(() => queue.Dequeue());
        Assert.Throws(() => queue.Peek());
    }

    test public static void QueueIteratesFrontToBack()
    {
        Queue<int> queue = new Queue<int>();
        queue.Enqueue(1);
        queue.Enqueue(2);
        queue.Enqueue(3);
        // FIFO: der foreach läuft von vorn nach hinten.
        AssertCollection.Equal(new int[] { 1, 2, 3 }, queue.ToList().ToArray());
    }

    test public static void HashSetRejectsDuplicates()
    {
        HashSet<string> unique = new HashSet<string>();
        Assert.True(unique.Add("a"));
        Assert.False(unique.Add("a"));
        Assert.True(unique.Add("b"));
        Assert.Equal(2, unique.Count);
        Assert.True(unique.Contains("b"));
        Assert.True(unique.Remove("b"));
        Assert.False(unique.Remove("b"));
        Assert.Equal(1, unique.Count);
        unique.Clear();
        Assert.Equal(0, unique.Count);
    }

    test public static void HashSetFromEnumerableAndIteration()
    {
        List<int> numbers = new List<int>();
        numbers.Add(1);
        numbers.Add(2);
        numbers.Add(2);
        numbers.Add(3);
        HashSet<int> unique = new HashSet<int>(numbers);
        Assert.Equal(3, unique.Count);
        int sum = 0;
        foreach (int value in unique)
        {
            sum = sum + value;
        }
        Assert.Equal(6, sum);
    }
}
