// Unit-Tests für System.StringBuilder — der veränderliche Text-Puffer.
using System;
using System.UnitTest;

public class StringBuilderTests
{
    test public static void AppendVariantsAndToString()
    {
        var sb = new StringBuilder();
        sb.Append("text: ").Append(42).Append(" / ").Append(2.5).Append(" / ").Append(true);
        string text = sb.ToString();
        Assert.Equal("text: 42 / 2.5 / true", text);
        Assert.Equal(text.Length, sb.Length);
    }

    test public static void AppendCharAndObject()
    {
        var sb = new StringBuilder();
        sb.Append('x');
        sb.Append(99);
        Assert.Equal("x99", sb.ToString());
    }

    test public static void AppendLineSeparates()
    {
        var sb = new StringBuilder("erste");
        sb.AppendLine();
        sb.AppendLine("zweite");
        string text = sb.ToString();
        Assert.True(text.StartsWith("erste\n"));
        Assert.True(text.EndsWith("zweite\n"));
        Assert.Equal("erste\nzweite\n".Length, text.Length);
    }

    test public static void ConstructorSeedsAndClear()
    {
        var sb = new StringBuilder("start");
        Assert.Equal("start", sb.ToString());
        sb.Append("+mehr");
        Assert.Equal("start+mehr", sb.ToString());
        sb.Clear();
        Assert.Equal(0, sb.Length);
        Assert.Equal("", sb.ToString());
    }

    test public static void ChainingReturnsSameBuilder()
    {
        var sb = new StringBuilder();
        sb.Append("a").Append("b").Append("c");
        Assert.Equal("abc", sb.ToString());
    }
}
