// Brückenklasse für das primitive "char".
// Zeichenklassen (Ziffer, Buchstabe, Zwischenraum) sind rohe VM-Fähigkeiten.
namespace System
{
    public class Char
    {
        public static extern bool IsDigit(char c);

        public static extern bool IsLetter(char c);

        public static extern bool IsWhiteSpace(char c);
    }
}
