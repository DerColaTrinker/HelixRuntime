// Brückenklasse für das primitive "int".
// int.Parse ist komplett in HCS implementiert – Zeichen für Zeichen über
// den String-Indexer. Nur die Umwandlung int -> string bleibt ein
// Intrinsic (ohne double-Zahlenkammern reicht das hier völlig).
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

        // int -> string (rohe VM-Fähigkeit).
        public override extern string ToString();
    }
}
