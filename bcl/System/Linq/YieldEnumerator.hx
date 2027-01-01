// Der Iterator-Zustand: Feld 0 = Handle des eingefrorenen Frames, Feld 1 =
// das zuletzt gelieferte Element (die VM schreibt es bei jedem MoveNext).
// Die HCS-Feldreihenfolge entspricht der Slot-Reihenfolge — deshalb muss
// handle vor current deklariert bleiben.
namespace System.Linq
{
    public class YieldEnumerator<T> : System.Collections.IEnumerator<T>
    {
        private int handle;
        private T current;

        public YieldEnumerator(int handle)
        {
            this.handle = handle;
        }

        public bool MoveNext()
        {
            return Generators.Resume(this);
        }

        public T Current
        {
            get { return this.current; }
        }
    }
}
