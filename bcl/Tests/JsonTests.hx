// Unit-Tests für System.Json: Parse/TryParse (rekursiver Abstieg),
// Write/WriteIndented und Musterproben über den Baum.
using System;
using System.Json;
using System.Linq;
using System.UnitTest;

public class JsonTests
{
    test public static void ParseObjectWithAllTypes()
    {
        JsonValue root = JsonReader.Parse(
            "{\"name\":\"Anna\",\"age\":31,\"active\":true,\"leer\":null,\"numbers\":[1,2,3],\"child\":{\"city\":\"Berlin\"}}");
        if (root is JsonObject obj)
        {
            Assert.Equal(6, obj.Count);
            Assert.True(obj.ContainsKey("name"));
            Assert.False(obj.ContainsKey("nirgends"));
            AssertCollection.Equal(
                new string[] { "name", "age", "active", "leer", "numbers", "child" },
                obj.Names().ToArray());

            if (obj["name"] is JsonString name)
            {
                Assert.Equal("Anna", name.Value);
            }
            else { Assert.Fail("name sollte ein String sein"); }

            if (obj["age"] is JsonNumber age)
            {
                Assert.Equal(31.0, age.Value, 0.0001);
            }
            else { Assert.Fail("age sollte eine Zahl sein"); }

            if (obj["active"] is JsonBool active)
            {
                Assert.True(active.Value);
            }
            else { Assert.Fail("active sollte ein Bool sein"); }

            Assert.True(obj["leer"] is JsonNull);
        }
        else { Assert.Fail("Wurzel sollte ein Objekt sein"); }
    }

    test public static void ParseNestedObjectAndArray()
    {
        JsonValue root = JsonReader.Parse("{\"child\":{\"city\":\"Berlin\"},\"numbers\":[1,2,3]}");
        if (root is JsonObject obj)
        {
            if (obj["child"] is JsonObject child)
            {
                if (child["city"] is JsonString city)
                {
                    Assert.Equal("Berlin", city.Value);
                }
                else { Assert.Fail("city sollte ein String sein"); }
            }
            else { Assert.Fail("child sollte ein Objekt sein"); }

            if (obj["numbers"] is JsonArray numbers)
            {
                Assert.Equal(3, numbers.Count);
                double sum = 0;
                foreach (JsonValue element in numbers)
                {
                    sum = sum + ((JsonNumber)element).Value;
                }
                Assert.Equal(6.0, sum, 0.0001);
                // JsonArray ist IEnumerable<JsonValue> — LINQ direkt darauf.
                Assert.Equal(2, numbers.Where(e => ((JsonNumber)e).Value > 1.5).Count());
            }
            else { Assert.Fail("numbers sollte ein Array sein"); }
        }
        else { Assert.Fail("Wurzel sollte ein Objekt sein"); }
    }

    test public static void ParseBareValues()
    {
        Assert.True(JsonReader.Parse("42") is JsonNumber);
        Assert.True(JsonReader.Parse("true") is JsonBool);
        Assert.True(JsonReader.Parse("null") is JsonNull);
        if (JsonReader.Parse("\"text\"") is JsonString text)
        {
            Assert.Equal("text", text.Value);
        }
        else { Assert.Fail("sollte ein String sein"); }
    }

    test public static void TryParseReportsErrorsInsteadOfThrowing()
    {
        if (JsonReader.TryParse("{\"x\":1}", out JsonValue value))
        {
            Assert.True(value is JsonObject);
        }
        else { Assert.Fail("Gueltiges JSON sollte parsen"); }

        Assert.False(JsonReader.TryParse("{kaputt", out JsonValue nothing));
        Assert.Throws(() => JsonReader.Parse("{kaputt"));
    }

    test public static void WriteIsCompactAndRoundtripStable()
    {
        JsonValue root = JsonReader.Parse(
            "{\"b\":true,\"n\":-2.5,\"s\":\"mit \\\"Anfuehrung\\\"\",\"l\":[1,null,2]}");
        string compact = JsonWriter.Write(root);
        // Kompakt heißt: keine Leerzeichen außerhalb von Text-Werten.
        Assert.False(compact.Contains(": "));
        // Roundtrip: erneut parsen und schreiben liefert denselben Text.
        Assert.Equal(compact, JsonWriter.Write(JsonReader.Parse(compact)));
    }

    test public static void WriteIndentedUsesNewlines()
    {
        string indented = JsonWriter.WriteIndented(JsonReader.Parse("{\"a\":[1,2]}"));
        Assert.True(indented.Contains("\n"));
        // Die kompakte Form desselben Baums bleibt ohne Umbrüche.
        Assert.False(JsonWriter.Write(JsonReader.Parse(indented)).Contains("\n"));
    }
}
