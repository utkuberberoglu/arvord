using App.Application.Texts;
using App.Application.Features.Chat;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Data.Common;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>
    /// Message search on SQL Server: the full-text index on ChannelMessages.SearchText (made at start: SqlServerEngine.EnsureSearch) - an inverted index,
    /// so the cost follows the matches, not the table. No LIKE fallback: without the index the search says so. A PostgreSQL
    /// provider would do the same over a tsvector column.
    /// </summary>
    public sealed class SqlServerMessageSearch(AppDbContext db) : IMessageSearch
    {
        // Only the best-ranked candidates are taken before they are sorted by date (a very common word would otherwise
        // make the server collect every match first).
        private const int Candidates = 5000;

        public async Task<string?> UnavailableReasonAsync()
        {
            await using var command = Command(
                "SELECT CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int) * " +
                "(SELECT COUNT(*) FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.ChannelMessages'))");
            var ready = Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
            return ready
                ? null
                : Text.Of("search.messagesNotSetUpSqlServer");
        }

        public async Task<List<Guid>> FindAsync(IReadOnlyList<string> words, IReadOnlyCollection<Guid> channelIds, int take)
        {
            if (words.Count == 0 || channelIds.Count == 0)
                return [];
            // Every word must appear as a word start: "report*" AND "ready*". Words are letters and digits only.
            var terms = string.Join(" AND ", words.Select(w => $"\"{w}*\""));
            await using var command = Command($"""
                SELECT TOP (@take) m.Id
                FROM CONTAINSTABLE(dbo.ChannelMessages, SearchText, @terms, {Candidates}) AS ft
                JOIN dbo.ChannelMessages m ON m.Id = ft.[KEY]
                WHERE m.IsDeleted = 0
                  AND m.ChannelId IN (SELECT TRY_CONVERT(UNIQUEIDENTIFIER, value) FROM STRING_SPLIT(@channels, ','))
                ORDER BY m.CreatedAt DESC, m.Id
                """);
            Parameter(command, "terms", terms, DbType.String);
            Parameter(command, "channels", string.Join(',', channelIds), DbType.String);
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
