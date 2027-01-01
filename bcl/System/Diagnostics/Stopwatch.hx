// Misst verstrichene Zeit über die Monoton-Uhr (VM-Intrinsic):
// Start/Stop akkumulieren, Reset setzt auf null, Restart beides zusammen.
namespace System.Diagnostics
{
    public class Stopwatch
    {
        private long startTicks = 0;
        private long elapsedTicks = 0;
        private bool isRunning = false;

        private static extern long GetTimestamp();

        public Stopwatch()
        {
        }

        public static Stopwatch StartNew()
        {
            Stopwatch uhr = new Stopwatch();
            uhr.Start();
            return uhr;
        }

        public void Start()
        {
            if (!this.isRunning)
            {
                this.startTicks = GetTimestamp();
                this.isRunning = true;
            }
        }

        public void Stop()
        {
            if (this.isRunning)
            {
                this.elapsedTicks = this.elapsedTicks + (GetTimestamp() - this.startTicks);
                this.isRunning = false;
            }
        }

        public void Reset()
        {
            this.elapsedTicks = 0;
            this.isRunning = false;
        }

        public void Restart()
        {
            this.elapsedTicks = 0;
            this.Start();
        }

        public bool IsRunning
        {
            get { return this.isRunning; }
        }

        /// <summary>Die verstrichenen Zeit-Ticks (100 ns Einheiten, wie in .NET).</summary>
        public long ElapsedTicks
        {
            get
            {
                long ticks = this.elapsedTicks;
                if (this.isRunning) { ticks = ticks + (GetTimestamp() - this.startTicks); }
                return ticks;
            }
        }

        /// <summary>Die verstrichene Zeit in Millisekunden.</summary>
        public long ElapsedMilliseconds
        {
            get { return this.ElapsedTicks / 10000; }
        }
    }
}
