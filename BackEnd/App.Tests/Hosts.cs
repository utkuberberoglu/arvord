using App.Testing;
using System.Collections.Concurrent;

[assembly: AssemblyFixture(typeof(App.Tests.Hosts))]

namespace App.Tests
{
    /// <summary>
    /// One API per engine for the whole run, started when its first test asks for it (Hosts.For) and dropped with its
    /// scratch database at the end. The tests share it: each test makes its own data with names of its own, so they run in
    /// any order and side by side. An engine without a test server skips its tests, saying why.
    /// </summary>
    public sealed class Hosts : IAsyncDisposable
    {
        private static readonly ConcurrentDictionary<string, Lazy<Task<ApiHost>>> Started = new();

        public static Task<ApiHost> For(string engine)
        {
            if (TestServers.WhyNot(engine) is string why)
                Assert.Skip(why);
            return Started.GetOrAdd(engine, e => new Lazy<Task<ApiHost>>(() => StartAsync(e))).Value;
        }

        private static Task<ApiHost> StartAsync(string engine)
        {
            var server = TestServers.For(engine)!;
            foreach (var name in ScratchDatabase.DropLeftovers(engine, server))
                Console.WriteLine($"Dropped {name}, left on {engine} by an earlier test run.");
            return ApiHost.StartAsync(engine, server, typeof(Hosts).Assembly);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var (engine, started) in Started.Where(s => s.Value.IsValueCreated))
            {
                ApiHost host;
                try
                {
                    host = await started.Value;
                }
                catch (Exception)
                {
                    continue; // it never started: its failure was the tests' own (each test that asked for it says why)
                }
                try
                {
                    await host.DisposeAsync();
                }
                catch (Exception error)
                {
                    // Said aloud: a scratch database left behind is dropped by the next run after a day, or by hand.
                    Console.Error.WriteLine($"The {engine} test database {host.Database} could not be dropped: {error.Message}");
                }
            }
        }
    }

    /// <summary>The engines a system test runs on: [Theory, ClassData(typeof(Engines))] with a string engine parameter.</summary>
    public sealed class Engines : TheoryData<string>
    {
        public Engines()
        {
            foreach (var engine in TestServers.Engines)
                Add(engine);
        }
    }
}
