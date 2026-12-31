// Der Enumerator für ArrayList: getrennte Klasse (verschachtelte Klassen
// gibt es in HCS noch nicht), hält die Liste und die aktuelle Position.
namespace System.Collections
{
    public class ArrayListEnumerator : IEnumerator
    {
        private ArrayList liste;
        private int index;

        public ArrayListEnumerator(ArrayList liste)
        {
            this.liste = liste;
            this.index = -1;
        }

        public bool MoveNext()
        {
            this.index = this.index + 1;
            return this.index < this.liste.Count;
        }

        public object Current
        {
            get { return this.liste[this.index]; }
        }
    }
}
