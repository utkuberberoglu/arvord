using App.Application.Texts;
using App.Application.Features.Projects;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Data.Common;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>
    /// Ticket search on SQL Server: the full-text indexes on ProjectTickets.SearchText and ProjectTicketComments.SearchText
    /// (made at start: SqlServerEngine.EnsureSearch) - inverted indexes, so the cost follows the matches, not the tables.
    /// </summary>
    public sealed class SqlServerTicketSearch(AppDbContext db) : ITicketSearch
    {
        // Only the best-ranked candidates of each index are taken before they are sorted (as the message search does).
        private const int Candidates = 5000;

        public async Task<string?> UnavailableReasonAsync()
        {
            await using var command = Command(
                "SELECT CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int) * " +
                "(SELECT COUNT(*) FROM sys.fulltext_indexes WHERE object_id IN (OBJECT_ID(N'dbo.ProjectTickets'), OBJECT_ID(N'dbo.ProjectTicketComments')))");
            return Convert.ToInt32(await command.ExecuteScalarAsync()) >= 2
                ? null
                : Text.Of("search.ticketsNotSetUpSqlServer");
        }

        public async Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> projectIds, int take)
        {
            if (words.Count == 0 || projectIds.Count == 0)
                return [];
            // Every word must appear as a word start, in the ticket's own text or in one of its comments.
            var terms = string.Join(" AND ", words.Select(w => $"\"{w}*\""));
            await using var command = Command($"""
                SELECT TOP (@take) t.Id
                FROM dbo.ProjectTickets t
                WHERE t.IsDeleted = 0
                  AND t.ProjectId IN (SELECT TRY_CONVERT(UNIQUEIDENTIFIER, value) FROM STRING_SPLIT(@projects, ','))
                  AND t.Id IN (
                      SELECT ft.[KEY] FROM CONTAINSTABLE(dbo.ProjectTickets, SearchText, @terms, {Candidates}) AS ft
                      UNION
                      SELECT c.ProjectTicketId
                      FROM CONTAINSTABLE(dbo.ProjectTicketComments, SearchText, @terms, {Candidates}) AS fc
                      JOIN dbo.ProjectTicketComments c ON c.Id = fc.[KEY]
                      WHERE c.IsDeleted = 0)
                ORDER BY COALESCE(t.UpdatedAt, t.CreatedAt) DESC, t.Id
                """);
            Parameter(command, "terms", terms, DbType.String);
            Parameter(command, "projects", string.Join(',', projectIds), DbType.String);
            Parameter(command, "take", take, DbType.Int32);
            var found = new List<Guid>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                found.Add(reader.GetGuid(0));
            return found;
        }

        // A command on the context's connection (EF keeps it open for the request and closes it on dispose).
        private DbCommand Command(string sql)
        {
            var connection = db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                db.Database.OpenConnection();
            var command = connection.CreateCommand();
            command.CommandText = sql;
            return command;
        }

        private static void Parameter(DbCommand command, string name, object? value, DbType type)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@" + name;
            parameter.DbType = type;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }
}
