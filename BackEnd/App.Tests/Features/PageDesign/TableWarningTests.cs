using App.Application.Features.PageDesigner;
using App.Application.Features.Processes;
using App.Repositories;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Leaves;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace App.Tests.Features.PageDesign
{
    /// <summary>
    /// What a process's table could not take as its class says shows on the table in the page designer (user request
    /// 2026-11-27: not only in the API's log; BackEnd/CLAUDE.md "Process data", IProcessDataWarnings): a column the class no
    /// longer has, and a column whose NULL differs from the code (a change of [Required] or of "?", not seen before), each
    /// saying what to do. The tables are made again at each start and compile; what was fixed is gone with the next making.
    /// </summary>
    public sealed class TableWarningTests
    {
        private static async Task SqlAsync(ApiHost host, string sql)
        {
            using var scope = host.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlRawAsync(sql);
        }

        // The tables made again, as at a start or after a compile.
        private static async Task EnsureAsync(ApiHost host)
        {
            using var scope = host.Services.CreateScope();
            var catalog = scope.ServiceProvider.GetRequiredService<IProcessCatalog>();
            await scope.ServiceProvider.GetRequiredService<IProcessDataStore>().EnsureTablesAsync(catalog.Modules, catalog.Processes);
        }

        private static async Task<ProcessTableDto> TableAsync(Person admin, string name) =>
            (await admin.Api.Get<PageDesignDto>($"api/PageDesign/{LeavesProcess.Id}")).Ok().ProcessTables.Single(t => t.Name == name);

        [Theory, ClassData(typeof(Engines))]
        public async Task A_column_the_class_no_longer_has_shows_on_its_table_until_it_is_gone(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var admin = await host.Admin();

            await SqlAsync(host, "ALTER TABLE \"process\".\"Leaves_LeaveKind\" ADD \"Extra\" int NULL");
            try
            {
                await EnsureAsync(host);
                var table = await TableAsync(admin, "LeaveKind");
                Assert.Contains(table.Warnings, w => w.StartsWith("\"process\".\"Leaves_LeaveKind\".Extra is no longer in LeaveKind; it was kept", StringComparison.Ordinal));
            }
            finally
            {
                await SqlAsync(host, "ALTER TABLE \"process\".\"Leaves_LeaveKind\" DROP COLUMN \"Extra\"");
                await EnsureAsync(host);
            }
            Assert.Empty((await TableAsync(admin, "LeaveKind")).Warnings);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_column_that_may_be_empty_while_the_code_requires_it_shows_on_its_table(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var admin = await host.Admin();
            var (loosen, tighten) = engine == "PostgreSql"
                ? ("ALTER TABLE \"process\".\"Leaves_Absence\" ALTER COLUMN \"Who\" DROP NOT NULL",
                   "ALTER TABLE \"process\".\"Leaves_Absence\" ALTER COLUMN \"Who\" SET NOT NULL")
                : ("ALTER TABLE \"process\".\"Leaves_Absence\" ALTER COLUMN \"Who\" nvarchar(100) NULL",
                   "ALTER TABLE \"process\".\"Leaves_Absence\" ALTER COLUMN \"Who\" nvarchar(100) NOT NULL");

            await SqlAsync(host, loosen);
            try
            {
                await EnsureAsync(host);
                var table = await TableAsync(admin, "Absence");
                Assert.Contains(table.Warnings, w => w.StartsWith("Absence.Who is required in code but may be empty in \"process\".\"Leaves_Absence\"", StringComparison.Ordinal));
            }
            finally
            {
                await SqlAsync(host, tighten);
                await EnsureAsync(host);
            }
            Assert.Empty((await TableAsync(admin, "Absence")).Warnings);
        }
    }
}
