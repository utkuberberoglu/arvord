using System.Diagnostics.Tracing;

namespace App.Testing
{
    /// <summary>
    /// Counts the bytes put on the large object heap (objects of 85,000 bytes and more: a whole file, a whole report held in
    /// memory) from the runtime's own GC events, in this process. The heap is cleaned only by the costliest collections, so a
    /// request that holds its whole content there makes the server's memory jump under load. The count is the runtime's
    /// sampling (one event per ~100 KB), close enough to tell "a few buffers" from "the whole thing, several times".
    /// The events come a little later than the allocations: a measurement waits until a known allocation of its own has
    /// arrived, before and after the work - and fails when it never arrives, rather than counting nothing.
    /// </summary>
    public sealed class LargeAllocations : EventListener
    {
        private const string Runtime = "Microsoft-Windows-DotNETRuntime";
        private const int MarkerBytes = 4 * 1024 * 1024;
        private long bytes;

        protected override void OnEventSourceCreated(EventSource source)
        {
            if (source.Name == Runtime)
                EnableEvents(source, EventLevel.Verbose, (EventKeywords)0x1); // GC
        }

        protected override void OnEventWritten(EventWrittenEventArgs e)
        {
            if (e.EventName?.StartsWith("GCAllocationTick", StringComparison.Ordinal) != true || e.Payload is null || e.PayloadNames is null)
                return;
            var kind = e.PayloadNames.IndexOf("AllocationKind");
            if (kind < 0 || Convert.ToInt32(e.Payload[kind]) != 1) // 1: the large object heap
                return;
            var amount = e.PayloadNames.IndexOf("AllocationAmount64") is var at and >= 0 ? at : e.PayloadNames.IndexOf("AllocationAmount");
            if (amount >= 0)
                Interlocked.Add(ref bytes, Convert.ToInt64(e.Payload[amount]));
        }

        /// <summary>The bytes the work put on the large object heap (all threads: run it where nothing else works).</summary>
        public async Task<long> MeasureAsync(Func<Task> work)
        {
            var start = await SettledAsync();
            await work();
            return await SettledAsync() - MarkerBytes - start;
        }

        // Waits until the count stands still, then allocates a marker of a known size and waits until its event is counted:
        // everything allocated before it is counted too.
        private async Task<long> SettledAsync()
        {
            var still = DateTime.UtcNow.AddSeconds(10);
            for (var last = Interlocked.Read(ref bytes); DateTime.UtcNow < still; )
            {
                await Task.Delay(500);
                var now = Interlocked.Read(ref bytes);
                if (now == last)
                    break;
                last = now;
            }
            var before = Interlocked.Read(ref bytes);
            var marker = new byte[MarkerBytes];
            GC.KeepAlive(marker);
            var until = DateTime.UtcNow.AddSeconds(15);
            while (DateTime.UtcNow < until)
            {
                if (Interlocked.Read(ref bytes) - before >= MarkerBytes - 256 * 1024)
                    return Interlocked.Read(ref bytes);
                await Task.Delay(50);
            }
            throw new InvalidOperationException("The runtime's GC events did not arrive: the large allocations cannot be measured here.");
        }
    }
}
