// Unit-Tests für System.String — die meistgenutzte BCL-Klasse, in HCS
// implementiert und hier direkt in HCS getestet.
using System;
using System.UnitTest;

public class StringTests
{
    test public static void LengthIndexerAndToCharArray()
    {
        string text = "hallo";
        Assert.Equal(5, text.Length);
        Assert.True(text[0] == 'h');
        Assert.True(text[4] == 'o');
        char[] zeichen = text.ToCharArray();
        Assert.Equal(5, zeichen.Length);
        Assert.True(zeichen[1] == 'a');
    }

    test public static void SubstringVariants()
    {
        string text = "helmholz";
        Assert.Equal("lmholz", text.Substring(2));
        Assert.Equal("lm", text.Substring(2, 2));
        Assert.Equal("helmholz", text.Substring(0));
    }

    test public static void CaseConversion()
    {
        Assert.Equal("HALLO", "hallo".ToUpper());
        Assert.Equal("HALLO", "HaLLo".ToUpper());
        Assert.Equal("hallo", "HALLO".ToLower());
    }

    test public static void ContainsIndexOfReplace()
    {
        string text = "eine kleine Beispielzeile";
        Assert.True(text.Contains("kleine"));
        Assert.False(text.Contains("grosse"));
        Assert.Equal(5, text.IndexOf("kleine"));
        Assert.Equal(-1, text.IndexOf("nirgends"));
        Assert.Equal("eine kleine Musterzeile", text.Replace("Beispiel", "Muster"));
    }

    test public static void TrimRemovesWhitespaceLikeDotNet()
    {
        Assert.Equal("hallo", "  hallo  ".Trim());
        Assert.Equal("hallo", "\n\t hallo \r\n".Trim());
        Assert.Equal("hallo welt", " hallo welt ".Trim());
    }

    test public static void StartsWithEndsWith()
    {
        string text = "helmholzstrasse";
        Assert.True(text.StartsWith("helm"));
        Assert.False(text.StartsWith("holz"));
        Assert.True(text.EndsWith("strasse"));
        Assert.False(text.EndsWith("helm"));
    }

    test public static void SplitAndJoin()
    {
        string[] teile = "a,b,c".Split(",");
        AssertCollection.Equal(new string[] { "a", "b", "c" }, teile);
        Assert.Equal(3, teile.Length);
        Assert.Equal("a-b-c", String.Join("-", teile));
        Assert.Equal("abc", String.Join("", teile));
    }

    test public static void PadLeftAndPadRight()
    {
        Assert.Equal("   ab", "ab".PadLeft(5));
        Assert.Equal("...ab", "ab".PadLeft(5, '.'));
        Assert.Equal("ab   ", "ab".PadRight(5));
        Assert.Equal("ab000", "ab".PadRight(5, '0'));
        Assert.Equal("hallo", "hallo".PadLeft(3));
        Assert.Equal("hallo", "hallo".PadRight(3));
    }

    test public static void Reverse()
    {
        Assert.Equal("ollah", "hallo".Reverse());
        Assert.Equal("a", "a".Reverse());
        Assert.Equal("", "".Reverse());
    }

    test public static void CompareToOrders()
    {
        Assert.True("a".CompareTo("b") < 0);
        Assert.True("b".CompareTo("a") > 0);
        Assert.True("a".CompareTo("a") == 0);
    }

    test public static void IsNullOrEmptyAndJoin()
    {
        Assert.True(String.IsNullOrEmpty(""));
        string leer = null;
        Assert.True(String.IsNullOrEmpty(leer));
        Assert.False(String.IsNullOrEmpty("x"));
        Assert.Equal("a.b.c", String.Join(".", new string[] { "a", "b", "c" }));
    }

    test public static void ConcatenationAndEmptyString()
    {
        string text = "helm" + "holz";
        Assert.Equal("helmholz", text);
        Assert.Equal(0, "".Length);
        Assert.Equal("x", "" + "x");
        Assert.Equal("7 mal", 7 + " mal");
    }
}
