// Ein lesbares Attribut aus den Metadaten: Name plus optionaler Wert.
// Wird über GetAttribute(i) von TypeInfo/MethodInfo/FieldInfo/PropertyInfo
// geliefert. Der Wert ist als Text dargestellt ("42", "true", "Begründung");
// Attribute ohne Argument liefern "".
namespace System.Reflection
{
    public class AttributeInfo
    {
        private string name;
        private string value;

        public string GetName()
        {
            return this.name;
        }

        public string GetValue()
        {
            return this.value;
        }
    }
}
