using App.Application.Features.Engine;
using App.Application.Features.Files;
using App.Application.Features.PageDesigner;
using App.Application.Features.Reports;
using App.Testing;
using System.Runtime;

namespace App.Tests.Features.Memory
{
    /// <summary>The memory tests measure the whole process: they run alone, after the others.</summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class MemoryCollection
    {
        public const string Name = "Memory";
    }

    /// <summary>
    /// The server's memory does not grow with the work it has done, and one request does not hold its whole content in memory
    /// (user request 2026-11-05: "no RAM bloat, no GC trouble"). What every request shares is kept within its limit - a saved
    /// version's content, read once, stays only while it is among the most recently used (Cache:Versions); an upload goes
    /// to its file as it is read; a report is written to the download as its rows are turned into text. Measured as the
    /// runtime counts it: the heap after a full collection, and the bytes put on the large object heap.
    /// </summary>
    [Collection(MemoryCollection.Name)]
    public sealed class MemoryTests
    {
        private const long MB = 1024 * 1024;

        [Theory, ClassData(typeof(Engines))]
        public async Task Opening_many_versions_keeps_no_more_of_them_in_memory_than_the_cache_holds(string engine)
        {
            if (TestServers.WhyNot(engine) is string why)
                Assert.Skip(why);
            await using var host = await ApiHost.StartAsync(engine, TestServers.For(engine)!, typeof(Hosts).Assembly,
                new Dictionary<string, string?> { ["Cache:Versions"] = "10" });
            var admin = await host.Admin();
            // A process with a large form (300 fields with long labels), so each version's content is large; Start's action
            // has no path, so each process ends at once and leaves no task behind.
            var process = await (await ProcessDesign.CreateAsync(admin, "Memory")).AddActionAsync("Start", "Send");
            var filler = new string('m', 80);
            PageDesignDto page = null!;
            for (var i = 0; i < 300; i++)
                page = (await admin.Api.Post<PageDesignDto>($"api/PageDesign/{process.Id}/Fields",
                    new SaveFieldRequest($"Field {i:000} {filler}", FieldDataTypes.Text))).Ok();
            var first = page.Fields.Single(f => f.Label.StartsWith("Field 000 ", StringComparison.Ordinal));

            // Each round: a change, a new version, used for new processes, one process started on it (its content read).
            var opened = 0;
            async Task OpenNewVersionsAsync(int count)
            {
                for (var n = 0; n < count; n++, opened++)
                {
                    (await admin.Api.Put<PageDesignDto>($"api/PageDesign/Fields/{first.Id}",
                        new SaveFieldRequest($"Field 000 v{opened} {filler}", FieldDataTypes.Text))).Ok();
                    (await process.TrySaveVersionAsync()).Ok();
                    (await process.TrySetStateAsync("Active", ProcessDesign.Latest(await process.VersionsAsync()).Id)).Ok();
                    await admin.StartAsync(process, "Send");
                }
            }

            await OpenNewVersionsAsync(15); // the cache full, the API warm
            var before = Heap();
            await OpenNewVersionsAsync(60);
            var grown = Heap() - before;
            Assert.True(grown < 4 * MB,
                $"After 60 more versions were opened the heap was {grown / (double)MB:0.0} MB larger ({grown / 60 / 1024} KB a version): "
                + "versions stay in memory beyond the cache (Cache:Versions = 10).");
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task An_upload_is_not_held_in_memory_whole(string engine)
        {
            var host = await Hosts.For(engine);
            var person = await host.NewPersonAsync(null);
            var content = new byte[4_000_000];
            for (var i = 0; i < content.Length; i++)
                content[i] = (byte)(i % 251);
            (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "notes.txt", content)).Ok(); // warm

            using var meter = new LargeAllocations();
            var large = await meter.MeasureAsync(async () =>
            {
                for (var i = 0; i < 5; i++)
                    (await person.Api.PostFile<UploadedFileDto>("api/Files?attachment=true", "notes.txt", content)).Ok();
            });
            var perUpload = large / 5;
            Assert.True(perUpload < content.Length / 4,
                $"Each upload of {content.Length / (double)MB:0.0} MB put {perUpload / (double)MB:0.0} MB on the large object heap: "
                + "the file is held in memory whole.");
        }

        [Fact]
        public async Task A_report_download_is_not_built_in_memory_whole()
        {
            var cell = new string('r', 40);
            var rows = Enumerable.Range(0, 20_000).Select(i => new { A = $"{i}", B = cell, C = cell, D = cell, E = cell }).ToList();
            var table = ReportTable.From("Big", ["A", "B", "C", "D", "E"], null, rows);
            var exporter = new CsvReportExporter();
            var download = new Counted();

            using var meter = new LargeAllocations();
            var large = await meter.MeasureAsync(() => exporter.WriteAsync(table, download));
            var size = download.Length;
            Assert.True(size > 3 * MB, $"the report is {size} bytes: it was not written");
            Assert.True(large < size / 4,
                $"Writing a {size / (double)MB:0.0} MB report put {large / (double)MB:0.0} MB on the large object heap: "
                + "the file is built in memory whole before it is sent.");
        }

        // A download that keeps nothing, only counts what is written to it (as a response's body: no reading, no seeking).
        private sealed class Counted : Stream
        {
            private long length;
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => length;
            public override long Position { get => length; set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => length += count;
        }

        // The heap after a full, compacting collection (the large object heap too): what is still kept.
        private static long Heap()
        {
            GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return GC.GetTotalMemory(forceFullCollection: true);
        }
    }
}
