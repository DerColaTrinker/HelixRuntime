// Brückenklasse für das primitive "bool".
// ToString ist in HCS implementiert (über den BindThis-Primitiv-Mapping).
namespace System
{
    public class Boolean
    {
        public override string ToString()
        {
            return this ? "true" : "false";
        }

        public static extern bool Parse(string text);
    }
}
