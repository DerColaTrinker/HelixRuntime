// Unit-Tests für System.Activator: Instanzen zur Laufzeit — nach Typname
// (mit und ohne Konstruktor-Argumente) und generisch als CreateInstance<T>.
using System;
using System.UnitTest;

/// Fixture: parameterloser UND parametrisierter Konstruktor.
public class Invoice
{
    public int number;
    public string customer;

    public Invoice()
    {
        this.number = 0;
        this.customer = null;
    }

    public Invoice(int number, string customer)
    {
        this.number = number;
        this.customer = customer;
    }
}

/// Fixture: NUR ein parametrisierter Konstruktor — der parameterlose
/// Aufruf muss eine MissingMethodException werfen.
public class OnlyWithArgs
{
    public int value;

    public OnlyWithArgs(int value)
    {
        this.value = value;
    }
}

/// Fixture für die Hierarchie-Prüfung: ein Basisklassen-Parameter nimmt
/// Instanzen der Ableitung an.
public class Vehicle
{
}

public class Car : Vehicle
{
}

public class Workshop
{
    public Vehicle vehicle;

    public Workshop(Vehicle vehicle)
    {
        this.vehicle = vehicle;
    }
}

public class ActivatorTests
{
    test public static void CreateInstanceByName()
    {
        object obj = Activator.CreateInstance("Invoice");
        if (obj is Invoice invoice)
        {
            Assert.Equal(0, invoice.number);
            Assert.True(invoice.customer == null);
        }
        else { Assert.Fail("Erwartet eine Invoice-Instanz"); }
    }

    test public static void CreateInstanceWithArguments()
    {
        object obj = Activator.CreateInstance("Invoice", 7, "Kaffee");
        if (obj is Invoice invoice)
        {
            Assert.Equal(7, invoice.number);
            Assert.Equal("Kaffee", invoice.customer);
        }
        else { Assert.Fail("Erwartet eine Invoice-Instanz"); }
    }

    test public static void CreateInstanceGeneric()
    {
        // Die generische Form liefert direkt den Zieltyp — kein Cast nötig.
        var invoice = Activator.CreateInstance<Invoice>();
        Assert.Equal(0, invoice.number);
    }

    test public static void CreateInstanceGenericWithArguments()
    {
        var item = Activator.CreateInstance<OnlyWithArgs>(42);
        Assert.Equal(42, item.value);
    }

    test public static void CreateInstanceAcceptsDerivedInstances()
    {
        // Ein Car ist ein Vehicle — der Basisklassen-Parameter nimmt es an.
        var car = Activator.CreateInstance<Car>();
        var workshop = Activator.CreateInstance<Workshop>(car);
        Assert.True(workshop.vehicle is Car);
    }

    test public static void CreateInstanceUnknownTypeThrows()
    {
        Assert.Throws(() => Activator.CreateInstance("Demo.ExistiertNicht"));
    }

    test public static void CreateInstanceMissingCtorThrows()
    {
        // OnlyWithArgs hat keinen parameterlosen Konstruktor.
        Assert.Throws(() => Activator.CreateInstance("OnlyWithArgs"));
    }

    test public static void CreateInstanceArgumentMismatchThrows()
    {
        // Ein string passt nicht zu dem einzigen Konstruktor (int).
        Assert.Throws(() => Activator.CreateInstance("OnlyWithArgs", "falsch"));
    }

    test public static void CreateInstanceNullArgumentForReferenceType()
    {
        // null ist für Referenz-Parameter erlaubt.
        var invoice = Activator.CreateInstance<Invoice>(3, null);
        Assert.Equal(3, invoice.number);
        Assert.True(invoice.customer == null);
    }
}
