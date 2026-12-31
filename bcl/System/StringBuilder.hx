// Effiziente String-Verkettung: appendet intern einen String und gibt
// ihn über ToString() zurück. Die VM optimiert String-Verkettung über
// .NET-Strings, daher ist diese Implementierung für v1 ausreichend.
namespace System
{
    public class StringBuilder
    {
        private string text;

        public StringBuilder()
        {
            this.text = "";
        }

        public StringBuilder(string initial)
        {
            this.text = initial;
        }

        public int Length
        {
            get { return this.text.Length; }
        }

        public StringBuilder Append(string value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder Append(char value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder Append(int value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder Append(double value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder Append(bool value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder Append(object value)
        {
            this.text = this.text + value;
            return this;
        }

        public StringBuilder AppendLine()
        {
            this.text = this.text + "\n";
            return this;
        }

        public StringBuilder AppendLine(string value)
        {
            this.text = this.text + value + "\n";
            return this;
        }

        public StringBuilder Clear()
        {
            this.text = "";
            return this;
        }

        public override string ToString()
        {
            return this.text;
        }
    }
}
