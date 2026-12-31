// Brückenklasse für das primitive "int".
// int.Parse ist komplett in HCS implementiert – Zeichen für Zeichen über
// Substring verglichen. Nur die Umwandlung int -> string bleibt ein
// Intrinsic (ohne char-Typ kann HCS Ziffern nicht direkt lesen).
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
            if (text.Substring(0, 1) == "-")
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
                int ziffer = ZifferVon(text.Substring(index, 1));
                if (ziffer < 0)
                {
                    throw new FormatException("Die Zeichenkette ist keine gültige Zahl: " + text);
                }
                wert = wert * 10 + ziffer;
                if (wert < 0)
                {
                    throw new OverflowException("Die Zahl ist zu groß für int: " + text);
                }
                index = index + 1;
            }

            return negativ ? -wert : wert;
        }

        // Liefert die Ziffer für ein Einzelzeichen oder -1.
        private static int ZifferVon(string zeichen)
        {
            if (zeichen == "0") { return 0; }
            if (zeichen == "1") { return 1; }
            if (zeichen == "2") { return 2; }
            if (zeichen == "3") { return 3; }
            if (zeichen == "4") { return 4; }
            if (zeichen == "5") { return 5; }
            if (zeichen == "6") { return 6; }
            if (zeichen == "7") { return 7; }
            if (zeichen == "8") { return 8; }
            if (zeichen == "9") { return 9; }
            return -1;
        }

        // int -> string (rohe VM-Fähigkeit, da HCS keine char-Ziffern lesen kann).
        // Überschreibt bewusst Object.ToString (für int-Werte).
        public override extern string ToString();
    }
}
