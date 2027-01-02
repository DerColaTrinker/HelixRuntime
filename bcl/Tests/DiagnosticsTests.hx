// Unit-Tests für System.Diagnostics.Stopwatch und System.Environment.
using System;
using System.Diagnostics;
using System.UnitTest;

public class DiagnosticsTests
{
    test public static void StopwatchMeasuresBusyWork()
    {
        var watch = Stopwatch.StartNew();
        Assert.True(watch.IsRunning);
        long sum = 0;
        for (int i = 0; i < 1000000; i++) { sum = sum + i; }
        Assert.True(sum > 0);
        Assert.True(watch.ElapsedTicks > 0);
        watch.Stop();
        Assert.False(watch.IsRunning);
        // Nach dem Stop bleibt die Zeit stehen.
        long frozen = watch.ElapsedTicks;
        Assert.Equal(frozen, watch.ElapsedTicks);
        Assert.Equal(frozen, watch.ElapsedTicks);
    }

    test public static void StopwatchRestartAndReset()
    {
        var watch = new Stopwatch();
        Assert.False(watch.IsRunning);
        Assert.Equal(0L, watch.ElapsedTicks);
        watch.Start();
        Assert.True(watch.IsRunning);
        watch.Reset();
        Assert.False(watch.IsRunning);
        Assert.Equal(0L, watch.ElapsedTicks);

        watch.Start();
        long sum = 0;
        for (int i = 0; i < 200000; i++) { sum = sum + i; }
        Assert.True(sum > 0);
        watch.Restart();
        // Restart startet neu und lässt die Uhr laufen.
        Assert.True(watch.IsRunning);
        Assert.True(watch.ElapsedMilliseconds >= 0);
        watch.Stop();
    }

    test public static void EnvironmentVariableAndOsName()
    {
        string path = Environment.GetEnvironmentVariable("PATH");
        Assert.True(path != null && path.Length > 0);
        Assert.True(Environment.GetEnvironmentVariable("__HEIX_NICHT_GESETZT__") == null);

        string os = Environment.GetOsName();
        Assert.True(os == "linux" || os == "windows" || os == "osx" || os == "unknown");
    }
}
