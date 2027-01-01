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
            bool negative = false;
            if (text[0] == '-')
            {
                negative = true;
                index = 1;
            }
            if (index >= text.Length)
            {
                throw new FormatException("Die Zeichenkette enthält keine Ziffern: " + text);
            }

            int value = 0;
            while (index < text.Length)
            {
                char z = text[index];
                if (z < '0' || z > '9')
                {
                    throw new FormatException("Die Zeichenkette ist keine gültige Zahl: " + text);
                }
                value = value * 10 + (z - '0');
                if (value < 0)
                {
                    throw new OverflowException("Die Zahl ist zu groß für int: " + text);
                }
                index = index + 1;
            }

            return negative ? -value : value;
        }

        // int -> string: div/mod-Loop mit char-Arithmetik (rein HCS).
        public override string ToString()
        {
            if (this == 0)
            {
                return "0";
            }
            bool negative = this < 0;
            int rest = negative ? -this : this;
            string result = "";
            while (rest > 0)
            {
                int digit = rest % 10;
                result = (char)('0' + digit) + result;
                rest = rest / 10;
            }
            return negative ? "-" + result : result;
        }
    }
}
