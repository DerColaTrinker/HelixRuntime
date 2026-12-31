// Brückenklasse für das primitive "double".
// Gleitkomma-Parsing und -Formatierung sind rohe VM-Fähigkeiten
// (rekursives Parsen von Exponenten wäre mit char möglich, aber aufwändig).
namespace System
{
    public class Double
    {
        public override extern string ToString();

        public static extern double Parse(string text);
    }
}
