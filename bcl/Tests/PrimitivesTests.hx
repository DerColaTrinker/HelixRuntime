// Unit-Tests für System.Math und System.Convert — die zahlenseitigen
// HCS-Wrapper über die VM-Intrinsics.
using System;
using System.UnitTest;

public class PrimitivesTests
{
    test public static void MathIntegerHelpers()
    {
        Assert.Equal(7, Math.Abs(-7));
        Assert.Equal(7, Math.Abs(7));
        Assert.Equal(2, Math.Min(2, 9));
        Assert.Equal(9, Math.Max(2, 9));
        Assert.Equal(-3, Math.Min(-3, -1));
        Assert.Equal(-1, Math.Max(-3, -1));
    }

    test public static void MathDoubleHelpers()
    {
        Assert.Equal(3.0, Math.Sqrt(9.0), 0.0001);
        Assert.Equal(1024.0, Math.Pow(2.0, 10.0), 0.0001);
        Assert.Equal(2.0, Math.Sqrt(4.0), 0.0001);
        Assert.Equal(3.0, Math.Floor(3.7), 0.0001);
        Assert.Equal(4.0, Math.Ceiling(3.2), 0.0001);
        Assert.Equal(-4.0, Math.Floor(-3.2), 0.0001);
        Assert.Equal(3.0, Math.Round(3.4), 0.0001);
        Assert.Equal(4.0, Math.Round(3.6), 0.0001);
    }

    test public static void ArrayElementsDefaultLikeDotNet()
    {
        // Neue Arrays starten bei 0/false — wie in .NET.
        int[] zahlen = new int[3];
        Assert.Equal(0, zahlen[0]);
        Assert.Equal(0, zahlen[2]);
        bool[] flaggen = new bool[2];
        Assert.False(flaggen[1]);
        long[] bigNumbers = new long[2];
        Assert.Equal(0L, bigNumbers[0]);
    }

    test public static void ConvertBetweenTextAndNumbers()
    {
        Assert.Equal("42", Convert.ToString(42));
        Assert.Equal(42, Convert.ToInt32("42"));
        Assert.Equal("2.5", Convert.ToString(2.5));
        Assert.Equal(2.5, Convert.ToDouble("2.5"), 0.0001);
        Assert.Equal(-17, Convert.ToInt32("-17"));
    }
}
