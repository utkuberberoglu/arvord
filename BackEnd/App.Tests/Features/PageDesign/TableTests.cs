using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Persistence.ProcessData;
using App.Repositories;
using App.Testing;
using App.Tests.Code.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Collections;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// The tables a process reads (README "Reading product tables", BackEnd/CLAUDE.md "Product tables (SDK)"; user decision
    /// 2026-11-09): process code and the page designer read every table of the product but the chat's - its conversations,
    /// messages and meetings - and the process schema's own records (user decision 2026-11-15), and a row never with
    /// a sign-in secret (a password, a security stamp, a two-step key, recovery codes, a computer's key, a phone's token); the
    /// page designer offers this process's own tables, the shared modules' and the product's, each group apart.
    /// </summary>
    public sealed class TableTests
    {
        private static readonly string[] Chat =
        [
            "ChannelMembers", "ChannelMessageFiles", "ChannelMessageMentions", "ChannelMessageReactions", "ChannelMessageVersions",
            "ChannelMessages", "Channels", "MeetingParticipants", "Meetings"
        ];

        // The process schema's own records - bookkeeping, not data: which table a data model owns, which of the process
        // data's migrations ran (EF's own migration record is not in the model).
        private static readonly string[] ProcessSchemaRecords = ["DataMigrations", "DataModels"];

        private static readonly string[] Secrets = ["PasswordHash", "SecurityStamp", "AuthenticatorKey", "RecoveryCodes", "KeyHash", "StampHash"];

        [Theory, ClassData(typeof(Engines))]
        public async Task Process_code_reads_every_table_but_the_chats(string engine)
        {
            var host = await Hosts.For(engine);
            await host.Admin(); // a person, so the people's tables have a row to read
            using var scope = host.Services.CreateScope();
            var model = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model.GetEntityTypes()
                .Select(t => t.GetTableName()).OfType<string>().ToHashSet();
            Assert.Equal(Chat.Concat(ProcessSchemaRecords).Order(), model.Except(ProductTables.Offered).Order());
            Assert.Empty(ProductTables.Offered.Except(model));

            // Every table class reads on this database: its columns are there, and its first row reads into it.
            var tables = scope.ServiceProvider.GetRequiredService<IProductTables>();
            var query = typeof(IProductTables).GetMethod(nameof(IProductTables.Query))!;
            var failed = new List<string>();
            foreach (var type in DataCatalog.Tables.Select(t => t.Type))
                try
                {
                    var rows = ((IEnumerable)query.MakeGenericMethod(type).Invoke(tables, null)!).GetEnumerator();
                    try { rows.MoveNext(); }
                    finally { (rows as IDisposable)?.Dispose(); }
                }
                catch (Exception e)
                {
                    failed.Add($"{type.Name}: {(e.InnerException ?? e).Message}");
                }
            Assert.Empty(failed);
        }

        [Fact]
        public void No_table_offers_a_sign_in_secret()
        {
            var columns = DataCatalog.Tables.SelectMany(t => t.Columns.Select(c => $"{t.Name}.{c.Name}")).ToList();
            Assert.DoesNotContain(columns, c => Secrets.Any(secret => c.EndsWith("." + secret, StringComparison.Ordinal)));
            Assert.DoesNotContain("UserDevice.Token", columns);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_page_designer_offers_the_shared_modules_tables_and_every_product_table(string engine)
        {
            var host = await Hosts.For(engine);
            var admin = await host.Admin();
            var process = await ProcessDesign.CreateAsync(admin, "Tables");
            var page = (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{process.Id}")).Ok();

            var shared = Assert.Single(page.DataTables, t => t.Name == nameof(SharedNote));
            Assert.True(shared.IsShared);
            Assert.False(shared.IsOwn);
            Assert.Contains(shared.Columns, c => c.Name == nameof(SharedNote.Text));
            // The product's: neither the process's own, another process's (2026-12-06) nor a shared module's.
            Assert.Equal(DataCatalog.Tables.Select(t => t.Name).Order(),
                page.DataTables.Where(t => !t.IsOwn && t.Process is null && !t.IsShared).Select(t => t.Name).Order());
        }
    }
}
