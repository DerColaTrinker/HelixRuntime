// Beispiel 2: Fibonacci – zeigt Schleifen, Arrays und Methodenaufrufe.
// Bauen:   helix build
// Starten: helix run bin/Fibonacci.hxa

using System;

namespace Fibonacci
{
    public class Program
    {
        public static void Main()
        {
            int[] folge = new int[15];
            folge[0] = 0;
            folge[1] = 1;
            for (int i = 2; i < folge.Length; i++)
            {
                folge[i] = folge[i - 1] + folge[i - 2];
            }

            Console.WriteLine("Die ersten " + folge.Length + " Fibonacci-Zahlen:");
            for (int i = 0; i < folge.Length; i++)
            {
                Console.Write(folge[i] + " ");
            }
            Console.WriteLine("");

            Console.WriteLine("Rekursiv: fib(10) = " + Fib(10));
        }

        // Klassische rekursive Definition – demonstriert CallVirt und den Aufrufstapel.
        public static int Fib(int n)
        {
            if (n < 2)
            {
                return n;
            }
            return Fib(n - 1) + Fib(n - 2);
        }
    }
}
