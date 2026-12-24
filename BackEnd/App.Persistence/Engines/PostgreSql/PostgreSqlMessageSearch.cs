using App.Application.Texts;
using App.Application.Features.Chat;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using System.Data;

namespace App.Persistence.Engines.PostgreSql
{
    /// <summary>
    /// Message search on PostgreSQL: ChannelMessages.SearchText's words ("SearchWords", a GIN index made at start by
    /// PostgreSqlEngine.EnsureSearch) - an inverted index, so the cost follows the matches, not the table. No LIKE fallback:
    /// without the index the search says so.
    /// </summary>
    public sealed class PostgreSqlMessageSearch(AppDbContext db) : IMessageSearch
    {
        public async Task<string?> UnavailableReasonAsync()
        {
            await using var command = Command("SELECT 1 FROM pg_indexes WHERE indexname = 'IX_ChanMessages_SearchWords'");
            return await command.ExecuteScalarAsync() is not null
                ? null
                : Text.Of("search.messagesNotSetUpPostgreSql");
        }

        public async Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> channelIds, int take)
        {
            if (words.Count == 0 || channelIds.Count == 0)
                return [];
            // Every word must appear as a word start; words are letters and digits only.
            await using var command = Command("""
                SELECT m."Id"
                FROM "ChannelMessages" m
                WHERE "SearchWords"(m."SearchText") @@ to_tsquery('simple', public.unaccent('public.unaccent', @terms))
                  AND m."IsDeleted" = FALSE
                  AND m."ChannelId" = ANY(@channels)
                ORDER BY m."CreatedAt" DESC, m."Id"
                LIMIT @take
                """);
            command.Parameters.Add(new NpgsqlParameter("terms", NpgsqlDbType.Text) { Value = PostgreSqlEngine.Query(words) });
            command.Parameters.Add(new NpgsqlParameter("channels", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = channelIds.ToArray() });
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
