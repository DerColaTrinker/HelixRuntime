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
            "{\"name\":\"Anna\",\"alter\":31,\"aktiv\":true,\"leer\":null,\"zahlen\":[1,2,3],\"kind\":{\"ort\":\"Berlin\"}}");
        if (root is JsonObject obj)
        {
            Assert.Equal(6, obj.Count);
            Assert.True(obj.ContainsKey("name"));
            Assert.False(obj.ContainsKey("nirgends"));
            AssertCollection.Equal(
                new string[] { "name", "alter", "aktiv", "leer", "zahlen", "kind" },
                obj.Names().ToArray());

            if (obj["name"] is JsonString name)
            {
                Assert.Equal("Anna", name.Value);
            }
            else { Assert.Fail("name sollte ein String sein"); }

            if (obj["alter"] is JsonNumber alter)
            {
                Assert.Equal(31.0, alter.Value, 0.0001);
            }
            else { Assert.Fail("alter sollte eine Zahl sein"); }

            if (obj["aktiv"] is JsonBool aktiv)
            {
                Assert.True(aktiv.Value);
            }
            else { Assert.Fail("aktiv sollte ein Bool sein"); }

            Assert.True(obj["leer"] is JsonNull);
        }
        else { Assert.Fail("Wurzel sollte ein Objekt sein"); }
    }

    test public static void ParseNestedObjectAndArray()
    {
        JsonValue root = JsonReader.Parse("{\"kind\":{\"ort\":\"Berlin\"},\"zahlen\":[1,2,3]}");
        if (root is JsonObject obj)
        {
            if (obj["kind"] is JsonObject kind)
            {
                if (kind["ort"] is JsonString ort)
                {
                    Assert.Equal("Berlin", ort.Value);
                }
                else { Assert.Fail("ort sollte ein String sein"); }
            }
            else { Assert.Fail("kind sollte ein Objekt sein"); }

            if (obj["zahlen"] is JsonArray zahlen)
            {
                Assert.Equal(3, zahlen.Count);
                double sum = 0;
                foreach (JsonValue element in zahlen)
                {
                    sum = sum + ((JsonNumber)element).Value;
                }
                Assert.Equal(6.0, sum, 0.0001);
                // JsonArray ist IEnumerable<JsonValue> — LINQ direkt darauf.
                Assert.Equal(2, zahlen.Where(e => ((JsonNumber)e).Value > 1.5).Count());
            }
            else { Assert.Fail("zahlen sollte ein Array sein"); }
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
        if (JsonReader.TryParse("{\"x\":1}", out JsonValue wert))
        {
            Assert.True(wert is JsonObject);
        }
        else { Assert.Fail("Gueltiges JSON sollte parsen"); }

        Assert.False(JsonReader.TryParse("{kaputt", out JsonValue nichts));
        Assert.Throws(() => JsonReader.Parse("{kaputt"));
    }

    test public static void WriteIsCompactAndRoundtripStable()
    {
        JsonValue root = JsonReader.Parse(
            "{\"b\":true,\"n\":-2.5,\"s\":\"mit \\\"Anfuehrung\\\"\",\"l\":[1,null,2]}");
        string kompakt = JsonWriter.Write(root);
        // Kompakt heißt: keine Leerzeichen außerhalb von Text-Werten.
        Assert.False(kompakt.Contains(": "));
        // Roundtrip: erneut parsen und schreiben liefert denselben Text.
        Assert.Equal(kompakt, JsonWriter.Write(JsonReader.Parse(kompakt)));
    }

    test public static void WriteIndentedUsesNewlines()
    {
        string eingerueckt = JsonWriter.WriteIndented(JsonReader.Parse("{\"a\":[1,2]}"));
        Assert.True(eingerueckt.Contains("\n"));
        // Die kompakte Form desselben Baums bleibt ohne Umbrüche.
        Assert.False(JsonWriter.Write(JsonReader.Parse(eingerueckt)).Contains("\n"));
    }
}
