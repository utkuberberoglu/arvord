using App.Testing;
using System.Collections.Concurrent;

namespace App.Tests
{
    /// <summary>
    /// Hosts of one test class alone (IClassFixture&lt;PrivateHosts&gt;): for tests that change what every other test relies on
    /// - the company's general rules, its only administrator - so a product bug there cannot spoil the shared hosts.
    /// Dropped when the class is done.
    /// </summary>
    public sealed class PrivateHosts : IAsyncDisposable
    {
        private readonly ConcurrentDictionary<string, Lazy<Task<ApiHost>>> started = new();

        public Task<ApiHost> For(string engine)
        {
            if (TestServers.WhyNot(engine) is string why)
                Assert.Skip(why);
            return started.GetOrAdd(engine, e => new Lazy<Task<ApiHost>>(
                () => ApiHost.StartAsync(e, TestServers.For(e)!, typeof(Hosts).Assembly))).Value;
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var (engine, lazy) in started.Where(s => s.Value.IsValueCreated))
            {
                try
                {
                    await (await lazy.Value).DisposeAsync();
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine($"A private {engine} test database could not be dropped: {error.Message}");
                }
            }
        }
    }
}
