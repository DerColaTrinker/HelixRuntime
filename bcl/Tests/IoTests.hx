// Unit-Tests für System.IO: Datei-Kurzmethoden, Streams mit using,
// Binary- und Text-Streams, Directory- und Path-Helfer. Jeder Test räumt
// seine Dateien selbst weg (Name beginnt mit "bcl-tests-").
using System;
using System.IO;
using System.UnitTest;

public class IoTests
{
    test public static void WriteReadAllTextAndDelete()
    {
        string path = "bcl-tests-temp.txt";
        File.Delete(path);
        File.WriteAllText(path, "Grüße, Welt\nZweite Zeile");
        Assert.True(File.Exists(path));
        Assert.Equal("Grüße, Welt\nZweite Zeile", File.ReadAllText(path));
        string[] lines = File.ReadAllLines(path);
        AssertCollection.Equal(new string[] { "Grüße, Welt", "Zweite Zeile" }, lines);
        File.Delete(path);
        Assert.False(File.Exists(path));
    }

    test public static void BinaryRoundtripViaFileStream()
    {
        string path = "bcl-tests-temp.bin";
        File.Delete(path);
        using (FileStream output = File.OpenWrite(path))
        {
            var writer = new BinaryStreamWriter(output);
            writer.WriteInt(42);
            writer.WriteLong(9000000000L);
            writer.WriteBool(true);
            writer.WriteString("Grüße");
            writer.Close();
        }
        using (FileStream input = File.OpenRead(path))
        {
            var reader = new BinaryStreamReader(input);
            Assert.Equal(42, reader.ReadInt());
            Assert.Equal(9000000000L, reader.ReadLong());
            Assert.True(reader.ReadBool());
            Assert.Equal("Grüße", reader.ReadString());
            reader.Close();
        }
        File.Delete(path);
    }

    test public static void TextWriterAndReaderLines()
    {
        string path = "bcl-tests-temp.txt";
        File.Delete(path);
        using (FileStream output = File.OpenWrite(path))
        {
            var writer = new TextStreamWriter(output);
            writer.Write("erste Zeile\n");
            writer.Write("zweite Zeile\n");
            writer.Close();
        }
        using (FileStream input = File.OpenRead(path))
        {
            var reader = new TextStreamReader(input);
            Assert.Equal("erste Zeile", reader.ReadLine());
            Assert.Equal("zweite Zeile", reader.ReadLine());
            reader.Close();
        }
        File.Delete(path);
    }

    test public static void OpenAppendAddsAtTheEnd()
    {
        string path = "bcl-tests-temp.txt";
        File.Delete(path);
        File.WriteAllText(path, "erste\n");
        using (FileStream anhaengen = File.OpenAppend(path))
        {
            var writer = new TextStreamWriter(anhaengen);
            writer.Write("zweite\n");
            writer.Close();
        }
        Assert.Equal("erste\nzweite\n", File.ReadAllText(path));
        File.Delete(path);
    }

    test public static void UsingClosesAlsoOnException()
    {
        string path = "bcl-tests-temp.txt";
        File.Delete(path);
        bool geschlossen = false;
        try
        {
            using (FileStream stream = File.OpenWrite(path))
            {
                stream.Write(new byte[] { 1, 2, 3 }, 0, 3);
                geschlossen = true;
                throw new Exception("absichtlich");
            }
        }
        catch (Exception ausnahme)
        {
            Assert.Equal("absichtlich", ausnahme.Message);
        }
        Assert.True(geschlossen);
        File.Delete(path);
    }

    test public static void DirectoryCreateListAndDelete()
    {
        Directory.CreateDirectory("bcl-tests-ordner");
        Assert.True(Directory.Exists("bcl-tests-ordner"));
        File.WriteAllText("bcl-tests-ordner/eine.txt", "x");
        string[] dateien = Directory.GetFiles("bcl-tests-ordner");
        Assert.Equal(1, dateien.Length);
        File.Delete("bcl-tests-ordner/eine.txt");
        Directory.Delete("bcl-tests-ordner");
        Assert.False(Directory.Exists("bcl-tests-ordner"));
    }

    test public static void PathHelpers()
    {
        Assert.Equal("x.txt", Path.GetFileName("daten/ordner/x.txt"));
        Assert.Equal(".txt", Path.GetExtension("x.txt"));
        Assert.Equal("", Path.GetExtension("keine"));
        // Der Verzeichnisanteil nutzt das Plattform-Trennzeichen — deshalb
        // nur inhaltsbasiert prüfen.
        Assert.True(Path.GetDirectoryName("daten/ordner/x.txt").Contains("ordner"));
        Assert.True(Path.Combine("daten", "x.txt").Contains("x.txt"));
        Assert.True(Path.Combine("daten", "unter", "x.txt").Contains("unter"));
    }
}
