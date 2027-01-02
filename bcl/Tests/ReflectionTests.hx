// Unit-Tests für System.Reflection: Package, TypeInfo, MethodInfo,
// PropertyInfo und AttributeInfo — gegen eine Fixture-Klasse in dieser
// Testdatei selbst.
using System;
using System.Reflection;
using System.UnitTest;

/// Fixture: wird über Reflection geprüft.
/// Repraesentiert einen Product im Bestand.
[Doc("Beispielklasse fuer die Reflection-Tests")]
public class Product
{
    /// Die Product-Nummer.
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
        Package package = Package.Current();
        Assert.True(package.GetTypeCount() > 0);
        Assert.True(package.GetTypeName(0).Length > 0);
        Assert.True(package.GetVersion().Length > 0);
    }

    test public static void FindTypeAndDocumentation()
    {
        TypeInfo info = Package.Current().FindType("Product");
        Assert.True(info != null);
        Assert.True(info.GetDocumentation().Contains("Product im Bestand"));
    }

    test public static void ClassAttributes()
    {
        TypeInfo info = Package.Current().FindType("Product");
        Assert.Equal(1, info.GetAttributeCount());
        AttributeInfo attribute = info.GetAttribute(0);
        Assert.Equal("Doc", attribute.GetName());
        Assert.Equal("Beispielklasse fuer die Reflection-Tests", attribute.GetValue());
    }

    test public static void MethodLookupWithAttributes()
    {
        TypeInfo info = Package.Current().FindType("Product");
        MethodInfo doubleMethod = null;
        MethodInfo[] all = info.GetMethods();
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].GetName() == "Double") { doubleMethod = all[i]; }
        }
        Assert.True(doubleMethod != null);
        Assert.Equal(1, doubleMethod.GetAttributeCount());
        Assert.Equal("Deprecated", doubleMethod.GetAttribute(0).GetName());
        Assert.Equal("NutzeDoubleNeu", doubleMethod.GetAttribute(0).GetValue());
    }

    test public static void PropertyLookup()
    {
        TypeInfo info = Package.Current().FindType("Product");
        // Die Fixture hat genau eine Property — der Index ist damit stabil.
        PropertyInfo price = info.GetProperty(0);
        Assert.True(price != null);
        Assert.True(price.GetDocumentation().Contains("Preis in Euro"));
    }
}
