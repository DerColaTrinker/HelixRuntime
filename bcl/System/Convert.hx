// Konvertierungen zwischen den Grundtypen – die ganzzahligen Varianten
// sind in HCS implementiert (über Int32.Parse/ToString); die
// Gleitkomma-Varianten nutzen die rohen VM-Fähigkeiten von double.
namespace System
{
    public static class Convert
    {
        public static string ToString(int value)
        {
            return value.ToString();
        }

        public static int ToInt32(string text)
        {
            return int.Parse(text);
        }

        public static string ToString(double value)
        {
            return value.ToString();
        }

        public static double ToDouble(string text)
        {
            return double.Parse(text);
        }
    }
}
