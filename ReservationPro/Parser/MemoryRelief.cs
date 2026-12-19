using System;
using System.Runtime;

namespace ReservationPro.Parser
{
    /// <summary>
    /// After a big job (matching all customers, importing a large decisions file) the memory it used is garbage,
    /// but the runtime keeps it reserved for the next allocations, so the IIS worker process stays large for hours.
    /// An aggressive, compacting collection gives that memory back to Windows. Only called after heavy work
    /// (a few times a day at most), never per request.
    /// </summary>
    public static class MemoryRelief
    {
        private static DateTime _last = DateTime.MinValue;
        private static readonly object Gate = new object();

        public static void AfterHeavyWork()
        {
            lock (Gate)
            {
                if (DateTime.UtcNow - _last < TimeSpan.FromMinutes(1)) return;
                _last = DateTime.UtcNow;
            }
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }
}
