// Beispiel 3: Objektorientierung – zeigt Vererbung, Properties, virtual/override,
// Auto-Properties, Indexer, statische Felder und die ArrayList aus der BCL.
// Bauen:   helix build
// Starten: helix run bin/Vererbung.hxa

using System;
using System.Collections;

namespace Vererbung
{
    // Basisklasse mit virtueller Methode und Properties.
    public class Form
    {
        private static int instanzen = 0;

        public string Name { get; set; }

        public int InstanzenNr
        {
            get { return instanzen; }
        }

        public Form(string name)
        {
            this.Name = name;
            instanzen = instanzen + 1;
        }

        // Virtuelle Methode: Unterklassen überschreiben sie.
        public virtual int Flaeche()
        {
            return 0;
        }

        public override string ToString()
        {
            return this.Name + " (Fläche " + this.Flaeche() + ")";
        }
    }

    public class Rechteck : Form
    {
        public int Breite { get; set; }
        public int Hoehe { get; set; }

        public Rechteck(int breite, int hoehe) : base("Rechteck")
        {
            this.Breite = breite;
            this.Hoehe = hoehe;
        }

        public override int Flaeche()
        {
            return this.Breite * this.Hoehe;
        }
    }

    public class Quadrat : Rechteck
    {
        public Quadrat(int seite) : base(seite, seite)
        {
            this.Name = "Quadrat";
        }
    }

    public class Program
    {
        public static void Main()
        {
            ArrayList formen = new ArrayList();
            formen.Add(new Rechteck(3, 4));
            formen.Add(new Quadrat(5));
            formen.Add(new Form("Unbekannt"));

            for (int i = 0; i < formen.Count; i++)
            {
                // Virtueller Dispatch: immer die überschriebene Flaeche() des
                // tatsächlichen Objekttyps wird aufgerufen.
                Console.WriteLine(formen[i]);
            }
            Console.WriteLine("Erzeugt: " + new Rechteck(1, 1).InstanzenNr + " Formen");
        }
    }
}
