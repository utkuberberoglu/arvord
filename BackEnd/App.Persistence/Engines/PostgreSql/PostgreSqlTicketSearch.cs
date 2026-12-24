using App.Application.Texts;
using App.Application.Features.Projects;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using System.Data;

namespace App.Persistence.Engines.PostgreSql
{
    /// <summary>
    /// Ticket search on PostgreSQL: the words of ProjectTickets.SearchText and ProjectTicketComments.SearchText ("SearchWords",
    /// GIN indexes made at start by PostgreSqlEngine.EnsureSearch) - inverted indexes, so the cost follows the matches.
    /// </summary>
    public sealed class PostgreSqlTicketSearch(AppDbContext db) : ITicketSearch
    {
        public async Task<string?> UnavailableReasonAsync()
        {
            await using var command = Command(
                "SELECT COUNT(*) FROM pg_indexes WHERE indexname IN ('IX_ProjTickets_SearchWords', 'IX_ProjTicketComments_SearchWords')");
            return Convert.ToInt32(await command.ExecuteScalarAsync()) >= 2
                ? null
                : Text.Of("search.ticketsNotSetUpPostgreSql");
        }

        public async Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> projectIds, int take)
        {
            if (words.Count == 0 || projectIds.Count == 0)
                return [];
            // Every word must appear as a word start, in the ticket's own text or in one of its comments.
            await using var command = Command("""
                SELECT t."Id"
                FROM "ProjectTickets" t
                WHERE t."IsDeleted" = FALSE
                  AND t."ProjectId" = ANY(@projects)
                  AND t."Id" IN (
                      SELECT x."Id" FROM "ProjectTickets" x
                      WHERE "SearchWords"(x."SearchText") @@ to_tsquery('simple', public.unaccent('public.unaccent', @terms))
                      UNION
                      SELECT c."ProjectTicketId" FROM "ProjectTicketComments" c
                      WHERE c."IsDeleted" = FALSE
                        AND "SearchWords"(c."SearchText") @@ to_tsquery('simple', public.unaccent('public.unaccent', @terms)))
                ORDER BY COALESCE(t."UpdatedAt", t."CreatedAt") DESC, t."Id"
                LIMIT @take
                """);
            command.Parameters.Add(new NpgsqlParameter("terms", NpgsqlDbType.Text) { Value = PostgreSqlEngine.Query(words) });
            command.Parameters.Add(new NpgsqlParameter("projects", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = projectIds.ToArray() });
            command.Parameters.Add(new NpgsqlParameter("take", NpgsqlDbType.Integer) { Value = take });
            var found = new List<Guid>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                found.Add(reader.GetGuid(0));
            return found;
        }

        // A command on the context's connection (EF keeps it open for the request and closes it on dispose).
        private NpgsqlCommand Command(string sql)
        {
            var connection = (NpgsqlConnection)db.Database.GetDbConnection();
            if (connection.State != ConnectionState.Open)
                db.Database.OpenConnection();
            return new NpgsqlCommand(sql, connection);
        }
    }
}
