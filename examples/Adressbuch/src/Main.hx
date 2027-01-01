// Beispiel: Ein kleines Adressbuch — zeigt die v1-Funktionen im
// Zusammenhang: Streams auf Dateien, using, structs, Lambdas, Tests
// mit Mocks und String-Interpolation.
//
// Bauen:   helix build
// Tests:   helix test
// Starten: helix run bin/Adressbuch.hxa

using System;
using System.IO;
using System.UnitTest;

namespace Adressbuch
{
    // ---- Das Modell ---------------------------------------------------

    /// Ein Eintrag im Adressbuch (unveränderlich).
    public struct Kontakt
    {
        public string Name { get; }
        public string Telefon { get; }

        public Kontakt(string name, string telefon)
        {
            this.Name = name;
            this.Telefon = telefon;
        }

        public static Kontakt operator +(Kontakt k, string nichtGenutzt) { return k; }
    }

    // ---- Die Ablage (Interface — lässt sich mocken) --------------------

    public interface IAblage
    {
        void Speichern(string zeile);
        string[] Lesen();
    }

    /// Dateibasierte Ablage (produktiv).
    public class DateiAblage : IAblage
    {
        private string pfad;
        public DateiAblage(string pfad) { this.pfad = pfad; }

        public void Speichern(string zeile)
        {
            using (FileStream datei = File.OpenAppend(this.pfad))
            {
                TextStreamWriter raus = new TextStreamWriter(datei);
                raus.WriteLine(zeile);      // hängt ans Ende an
            }
        }

        public string[] Lesen()
        {
            if (!File.Exists(this.pfad)) { return new string[0]; }
            return File.ReadAllLines(this.pfad);
        }
    }

    // ---- Die Logik (nur gegen das Interface — testbar mit Mocks) -------

    public class Adressbuch
    {
        private IAblage ablage;
        public Adressbuch(IAblage ablage) { this.ablage = ablage; }

        public void Hinzufügen(string name, string telefon)
        {
            this.ablage.Speichern(name + ";" + telefon);
        }

        public string Suche(string name)
        {
            foreach (string zeile in this.ablage.Lesen())
            {
                string[] teile = zeile.Split(";");
                if (teile[0] == name) { return teile[1]; }
            }
            return "";
        }
    }

    // ---- Tests: Logik gegen einen Mock, ohne echte Datei ---------------

    test public class AdressbuchTests
    {
        public static void FindetGespeicherteNummer()
        {
            Mock<IAblage> mock = new Mock<IAblage>();
            mock.SetupLesen(() => new string[] { "Anna;0123", "Ben;4567" });

            Adressbuch buch = new Adressbuch(mock);
            Assert.Equal("4567", buch.Suche("Ben"));
            Verify.Called(mock.Protokoll(), "Lesen");
        }

        public static void UnbekannterNameLiefertLeer()
        {
            Mock<IAblage> mock = new Mock<IAblage>();
            mock.SetupLesen(() => new string[0]);

            Adressbuch buch = new Adressbuch(mock);
            Assert.Equal("", buch.Suche("Chiara"));
        }

        [Timeout(500)]
        public static void SpeichernSchreibtInsProtokoll()
        {
            Mock<IAblage> mock = new Mock<IAblage>();
            Adressbuch buch = new Adressbuch(mock);
            buch.Hinzufügen("Ben", "4567");
            Verify.CallCount(mock.Protokoll(), "Speichern", 1);
        }
    }

    // ---- Das Programm --------------------------------------------------

    public class Program
    {
        public static void Main()
        {
            string pfad = Path.Combine("daten", "adressen.txt");
            Directory.CreateDirectory("daten");

            Adressbuch buch = new Adressbuch(new DateiAblage(pfad));
            buch.Hinzufügen("Anna", "0123");
            buch.Hinzufügen("Ben", "4567");

            string nummer = buch.Suche("Ben");
            Console.WriteLine($"Telefon von Ben: {nummer}");

            // Datei-Inhalt anzeigen (Streams, lambdas-artige Schleife)
            using (FileStream datei = File.OpenRead(pfad))
            {
                TextStreamReader leser = new TextStreamReader(datei);
                string zeile;
                while ((zeile = leser.ReadLine()) != null)
                {
                    Console.WriteLine($"  Eintrag: {zeile}");
                }
            }
        }
    }
}
