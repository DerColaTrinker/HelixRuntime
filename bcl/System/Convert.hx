// Konvertierungen zwischen den Grundtypen – beide in HCS implementiert:
// int -> string über die externe Int32.ToString(), string -> int über
// die in HCS geschriebene Int32.Parse-Methode.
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
    }
}
