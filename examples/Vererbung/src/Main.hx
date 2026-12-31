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
        public virtual int Area()
        {
            return 0;
        }

        public override string ToString()
        {
            return this.Name + " (Fläche " + this.Area() + ")";
        }
    }

    public class Rectangle : Form
    {
        public int Breite { get; set; }
        public int Hoehe { get; set; }

        public Rectangle(int width, int height) : base("Rectangle")
        {
            this.Breite = width;
            this.Hoehe = height;
        }

        public override int Area()
        {
            return this.Breite * this.Hoehe;
        }
    }

    public class Square : Rectangle
    {
        public Square(int side) : base(side, side)
        {
            this.Name = "Square";
        }
    }

    public class Program
    {
        public static void Main()
        {
            ArrayList formen = new ArrayList();
            formen.Add(new Rectangle(3, 4));
            formen.Add(new Square(5));
            formen.Add(new Form("Unbekannt"));

            for (int i = 0; i < formen.Count; i++)
            {
                // Virtueller Dispatch: immer die überschriebene Area() des
                // tatsächlichen Objekttyps wird aufgerufen.
                Console.WriteLine(formen[i]);
            }
            Console.WriteLine("Erzeugt: " + new Rectangle(1, 1).InstanzenNr + " Formen");
        }
    }
}
