using App.Testing;
using System.Collections.Concurrent;

namespace App.Tests
{
    /// <summary>
    /// Hosts of one test class alone (IClassFixture&lt;CodeWritingHosts&gt;) whose designers write process code, as on a
    /// development machine (ApiHost.ProcessCodeFolder; the shared hosts write none, as a customer's server): for the page
    /// designer's code - "Write to a table", what a deleted field leaves. The code they write is read as text, never compiled
    /// (the process code is the tests' own); what they open goes to a stand-in editor (ApiHost.Editors). Dropped, with the
    /// folder, when the class is done.
    /// </summary>
    public sealed class CodeWritingHosts : IAsyncDisposable
    {
        private readonly ConcurrentDictionary<string, Lazy<Task<ApiHost>>> started = new();

        public Task<ApiHost> For(string engine)
        {
            if (TestServers.WhyNot(engine) is string why)
                Assert.Skip(why);
            return started.GetOrAdd(engine, e => new Lazy<Task<ApiHost>>(
                () => ApiHost.StartAsync(e, TestServers.For(e)!, typeof(Hosts).Assembly, writesCode: true))).Value;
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
                    Console.Error.WriteLine($"A code-writing {engine} test database could not be dropped: {error.Message}");
                }
            }
        }
    }
}
