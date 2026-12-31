// Statische Hilfsmethoden für Arrays.
// Arrays sind in HCS Referenztypen mit dedizierten VM-Opcodes
// (NewArr, LdElem, StElem, LdLen). Diese Klasse bietet Operationen,
// die über die Roh-Opcodes hinausgehen (Sortieren, Suchen, Umkehren).
//
// HCS hat keine generischen Methoden, daher gibt es Überladungen für
// die häufigsten Array-Typen.
namespace System
{
    public static class Array
    {
        // ---- Sortieren (Bubble Sort — lehrreich, O(n²)) ----

        public static void Sort(int[] array)
        {
            for (int i = 0; i < array.Length - 1; i++)
            {
                for (int j = 0; j < array.Length - 1 - i; j++)
                {
                    if (array[j] > array[j + 1])
                    {
                        int temp = array[j];
                        array[j] = array[j + 1];
                        array[j + 1] = temp;
                    }
                }
            }
        }

        public static void Sort(string[] array)
        {
            for (int i = 0; i < array.Length - 1; i++)
            {
                for (int j = 0; j < array.Length - 1 - i; j++)
                {
                    if (array[j].CompareTo(array[j + 1]) > 0)
                    {
                        string temp = array[j];
                        array[j] = array[j + 1];
                        array[j + 1] = temp;
                    }
                }
            }
        }

        public static void Sort(double[] array)
        {
            for (int i = 0; i < array.Length - 1; i++)
            {
                for (int j = 0; j < array.Length - 1 - i; j++)
                {
                    if (array[j] > array[j + 1])
                    {
                        double temp = array[j];
                        array[j] = array[j + 1];
                        array[j + 1] = temp;
                    }
                }
            }
        }

        // ---- Suchen ----

        public static int IndexOf(int[] array, int value)
        {
            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] == value) { return i; }
            }
            return -1;
        }

        public static int IndexOf(string[] array, string value)
        {
            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] == value) { return i; }
            }
            return -1;
        }

        public static int IndexOf(double[] array, double value)
        {
            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] == value) { return i; }
            }
            return -1;
        }

        // ---- Umkehren ----

        public static void Reverse(int[] array)
        {
            int links = 0;
            int rechts = array.Length - 1;
            while (links < rechts)
            {
                int temp = array[links];
                array[links] = array[rechts];
                array[rechts] = temp;
                links++;
                rechts--;
            }
        }

        public static void Reverse(string[] array)
        {
            int links = 0;
            int rechts = array.Length - 1;
            while (links < rechts)
            {
                string temp = array[links];
                array[links] = array[rechts];
                array[rechts] = temp;
                links++;
                rechts--;
            }
        }

        public static void Reverse(double[] array)
        {
            int links = 0;
            int rechts = array.Length - 1;
            while (links < rechts)
            {
                double temp = array[links];
                array[links] = array[rechts];
                array[rechts] = temp;
                links++;
                rechts--;
            }
        }
    }
}
