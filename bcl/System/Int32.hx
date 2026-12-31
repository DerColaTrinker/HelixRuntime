// Brückenklasse für das primitive "int".
// int.Parse ist komplett in HCS implementiert – Zeichen für Zeichen über
// den String-Indexer. int.ToString ebenfalls (div/mod + char-Arithmetik).
namespace System
{
    public class Int32
    {
        // Parst eine Ganzzahl. Gültig: optional "-" gefolgt von Ziffern.
        // Ein Überlauf wird erkannt (das Ergebnis kippt ins Negative).
        public static int Parse(string text)
        {
            if (String.IsNullOrEmpty(text))
            {
                throw new FormatException("Die Zeichenkette ist leer.");
            }

            int index = 0;
            bool negativ = false;
            if (text[0] == '-')
            {
                negativ = true;
                index = 1;
            }
            if (index >= text.Length)
            {
                throw new FormatException("Die Zeichenkette enthält keine Ziffern: " + text);
            }

            int wert = 0;
            while (index < text.Length)
            {
                char z = text[index];
                if (z < '0' || z > '9')
                {
                    throw new FormatException("Die Zeichenkette ist keine gültige Zahl: " + text);
                }
                wert = wert * 10 + (z - '0');
                if (wert < 0)
                {
                    throw new OverflowException("Die Zahl ist zu groß für int: " + text);
                }
                index = index + 1;
            }

            return negativ ? -wert : wert;
        }

        // int -> string: div/mod-Loop mit char-Arithmetik (rein HCS).
        public override string ToString()
        {
            if (this == 0)
            {
                return "0";
            }
            bool negativ = this < 0;
            int rest = negativ ? -this : this;
            string erg = "";
            while (rest > 0)
            {
                int ziffer = rest % 10;
                erg = (char)('0' + ziffer) + erg;
                rest = rest / 10;
            }
            return negativ ? "-" + erg : erg;
        }
    }
}
