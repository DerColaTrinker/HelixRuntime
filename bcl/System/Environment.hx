// Beendet das Programm mit einem Exit-Code.
namespace System
{
    public static class Environment
    {
        public static extern void Exit(int code);

        /// <summary>Eine Umgebungsvariable (null, wenn nicht gesetzt).</summary>
        public static extern string GetEnvironmentVariable(string name);

        /// <summary>Das Betriebssystem: "windows", "linux", "osx" oder "unknown".</summary>
        public static extern string GetOsName();
    }
}
