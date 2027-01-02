// Unit-Tests für System.Reflection: Package, TypeInfo, MethodInfo,
// PropertyInfo und AttributeInfo — gegen eine Fixture-Klasse in dieser
// Testdatei selbst.
using System;
using System.Reflection;
using System.UnitTest;

/// Fixture: wird über Reflection geprüft.
/// Repraesentiert einen Artikel im Bestand.
[Doc("Beispielklasse fuer die Reflection-Tests")]
public class Artikel
{
    /// Die Artikel-Nummer.
    public int number;

    /// Der Preis in Euro.
    public double price { get; set; }

    [Deprecated("NutzeDoubleNeu")]
    public static int Double(int value) { return value * 2; }
}

public class ReflectionTests
{
    test public static void PackageCurrentMetadata()
    {
        Package paket = Package.Current();
        Assert.True(paket.GetTypeCount() > 0);
        Assert.True(paket.GetTypeName(0).Length > 0);
        Assert.True(paket.GetVersion().Length > 0);
    }

    test public static void FindTypeAndDocumentation()
    {
        TypeInfo info = Package.Current().FindType("Artikel");
        Assert.True(info != null);
        Assert.True(info.GetDocumentation().Contains("Artikel im Bestand"));
    }

    test public static void ClassAttributes()
    {
        TypeInfo info = Package.Current().FindType("Artikel");
        Assert.Equal(1, info.GetAttributeCount());
        AttributeInfo attribut = info.GetAttribute(0);
        Assert.Equal("Doc", attribut.GetName());
        Assert.Equal("Beispielklasse fuer die Reflection-Tests", attribut.GetValue());
    }

    test public static void MethodLookupWithAttributes()
    {
        TypeInfo info = Package.Current().FindType("Artikel");
        MethodInfo doppelt = null;
        MethodInfo[] alle = info.GetMethods();
        for (int i = 0; i < alle.Length; i++)
        {
            if (alle[i].GetName() == "Double") { doppelt = alle[i]; }
        }
        Assert.True(doppelt != null);
        Assert.Equal(1, doppelt.GetAttributeCount());
        Assert.Equal("Deprecated", doppelt.GetAttribute(0).GetName());
        Assert.Equal("NutzeDoubleNeu", doppelt.GetAttribute(0).GetValue());
    }

    test public static void PropertyLookup()
    {
        TypeInfo info = Package.Current().FindType("Artikel");
        // Die Fixture hat genau eine Property — der Index ist damit stabil.
        PropertyInfo preis = info.GetProperty(0);
        Assert.True(preis != null);
        Assert.True(preis.GetDocumentation().Contains("Preis in Euro"));
    }
}
