using App.Testing;
using System.Net;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// A stylesheet a folder's pages share (SDK 1.17, N1; BackEnd/CLAUDE.md "Process data and product tables"): the file
    /// App.Processes/&lt;Folder&gt;/Styles/&lt;name&gt;.css is served at /processes/styles/&lt;Folder&gt;/&lt;name&gt;.css to
    /// anyone (a page's style imports it by itself), as CSS; nothing else of the folder is.
    /// </summary>
    public sealed class SharedStyleTests
    {
        [Theory, ClassData(typeof(Engines))]
        public async Task A_folder_s_shared_stylesheet_is_served_to_its_pages(string engine)
        {
            var host = await Hosts.For(engine);
            // Outside Development the process files are read from the API's own folder (the build output).
            var folder = "Styles" + ApiHost.Unique();
            var styles = Path.Combine(AppContext.BaseDirectory, folder, "Styles");
            Directory.CreateDirectory(styles);
            const string css = ".bpm-page-root .trade-state { font-weight: 600; }";
            await File.WriteAllTextAsync(Path.Combine(styles, "trade.css"), css, TestContext.Current.CancellationToken);
            await File.WriteAllTextAsync(Path.Combine(styles, "notes.txt"), "not a stylesheet", TestContext.Current.CancellationToken);
            try
            {
                using var served = await host.Anonymous().Raw(HttpMethod.Get, $"/processes/styles/{folder}/trade.css");
                Assert.Equal(HttpStatusCode.OK, served.StatusCode);
                Assert.Equal("text/css", served.Content.Headers.ContentType?.MediaType);
                Assert.Equal(css, await served.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

                foreach (var path in new[] { $"/processes/styles/{folder}/notes.txt", $"/processes/styles/{folder}/missing.css" })
                {
                    using var refused = await host.Anonymous().Raw(HttpMethod.Get, path);
                    Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
                }
            }
            finally
            {
                Directory.Delete(Path.Combine(AppContext.BaseDirectory, folder), recursive: true);
            }
        }
    }
}
