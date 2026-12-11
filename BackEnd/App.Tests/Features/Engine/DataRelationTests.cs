using App.Application.Features.Pages;
using App.Testing;
using App.Tests.Code;
using App.Tests.Code.Leaves;
using System.Net;
using System.Text.Json;

namespace App.Tests.Features.Engine
{
    /// <summary>
    /// Process data relations written as in Entity Framework (SDK 1.17, user decision 2026-11-27; App.Sdk/Data.cs, README
    /// decision 8): when a row is written, a navigation that is set gives its key column the related row's Id, and a related
    /// row its table does not have yet is added with it - through a navigation, or in a list (pointing to the row); a related
    /// row the table has is only pointed to. A query may use a navigation, Include loads the related rows (through a
    /// navigation or a list), and without Include a navigation stays empty. An enum is kept and compared by its name. A row
    /// others point to is never removed - nor removed with them (no cascade): the refusal says who points to it, and the row
    /// goes once nothing does.
    /// </summary>
    public sealed class DataRelationTests
    {
        private static PageCallRequest Args(params (string Name, string Value)[] args) =>
            new(null, args.ToDictionary(a => a.Name, a => JsonSerializer.SerializeToElement(a.Value)));

        private static Task<Answer<T>> CallAsync<T>(Person person, string command, params (string Name, string Value)[] args) =>
            person.Api.Post<T>($"api/Processes/{LeavesProcess.Id}/Commands/{command}", Args(args));

        private static string NewKind() => "Kind " + Guid.NewGuid().ToString("N");

        [Theory, ClassData(typeof(Engines))]
        public async Task A_navigation_gives_its_key_column_the_related_rows_Id(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var person = await host.NewPersonAsync(null);
            var kind = NewKind();

            var kindId = (await CallAsync<Guid>(person, "add", ("kind", kind), ("who", "Ada"), ("how", "known"), ("reason", "Illness"))).Ok();

            Assert.NotEqual(Guid.Empty, kindId);
            var read = (await CallAsync<KindRead>(person, "read", ("kind", kind))).Ok();
            Assert.Equal(1, read.Kinds);
            Assert.Equal(new[] { "Ada" }, read.ByNavigation);
            Assert.Equal(new[] { kind }, read.Included);
            Assert.Equal(new[] { "Ada" }, read.Listed);
            Assert.Equal(new[] { "Ada" }, read.Ill);
            Assert.True(read.WithoutIncludeEmpty);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_list_reads_columns_of_the_tables_its_rows_point_to_in_the_query(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var person = await host.NewPersonAsync(null);
            var kind = NewKind();
            var kindId = (await CallAsync<Guid>(person, "add", ("kind", kind), ("who", "Eve"), ("how", "known"))).Ok();

            var row = Assert.Single((await CallAsync<List<AbsenceRow>>(person, "absences", ("kind", kind))).Ok());

            Assert.Equal(("Eve", kindId), (row.Who, row.KindId));
            Assert.Equal(person.Id, row.ById);
            Assert.Equal(kind, row.KindName);
            Assert.Equal(person.Email, row.ByEmail);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_related_row_its_table_does_not_have_yet_is_added_with_the_row(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var person = await host.NewPersonAsync(null);
            var kind = NewKind();

            var kindId = (await CallAsync<Guid>(person, "add", ("kind", kind), ("who", "Bo"), ("how", "new"))).Ok();

            Assert.NotEqual(Guid.Empty, kindId);
            var read = (await CallAsync<KindRead>(person, "read", ("kind", kind))).Ok();
            Assert.Equal(1, read.Kinds);
            Assert.Equal(new[] { "Bo" }, read.ByNavigation);
            Assert.Empty(read.Ill);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task The_rows_in_a_list_are_added_pointing_to_their_row(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var person = await host.NewPersonAsync(null);
            var kind = NewKind();

            var kindId = (await CallAsync<Guid>(person, "add", ("kind", kind), ("who", "Cy"), ("how", "list"))).Ok();

            Assert.NotEqual(Guid.Empty, kindId);
            var read = (await CallAsync<KindRead>(person, "read", ("kind", kind))).Ok();
            Assert.Equal(1, read.Kinds);
            Assert.Equal(new[] { "Cy" }, read.ByNavigation);
            Assert.Equal(new[] { "Cy" }, read.Listed);
        }

        [Theory, ClassData(typeof(Engines))]
        public async Task A_row_others_point_to_is_not_removed_and_the_refusal_says_who(string engine)
        {
            var host = await Hosts.For(engine);
            await CodedDesigns.LeavesAsync(host);
            var person = await host.NewPersonAsync(null);
            var kind = NewKind();
            (await CallAsync<Guid>(person, "add", ("kind", kind), ("who", "Di"), ("how", "known"))).Ok();

            var refused = (await CallAsync<JsonElement>(person, "remove", ("kind", kind))).Refused(HttpStatusCode.BadRequest);

            Assert.Contains(refused, error => error.Contains("is used by Absence (KindId)", StringComparison.Ordinal));
            var read = (await CallAsync<KindRead>(person, "read", ("kind", kind))).Ok();
            Assert.Equal(1, read.Kinds);
            Assert.Equal(new[] { "Di" }, read.ByNavigation);

            (await CallAsync<JsonElement>(person, "clear", ("kind", kind))).Ok();
            Assert.Equal(0, (await CallAsync<KindRead>(person, "read", ("kind", kind))).Ok().Kinds);
        }
    }
}
