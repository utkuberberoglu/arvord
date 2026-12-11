using App.Application.Texts;
using App.Application.Features.Search;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using System.Data;

namespace App.Persistence.Engines.PostgreSql
{
    /// <summary>
    /// Search on PostgreSQL: WorkflowSteps.SearchText's words ("SearchWords", a GIN index made at start by
    /// PostgreSqlEngine.EnsureSearch) - an inverted index, as SQL Server's full-text one, so the cost follows the matching
    /// steps. Every word must appear as a word start; accents do not count. No LIKE fallback: without the index the search
    /// says so.
    /// </summary>
    public sealed class PostgreSqlArchiveSearch(AppDbContext db) : IArchiveSearch
    {
        public async Task<string?> UnavailableReasonAsync() =>
            await Exists("SELECT 1 FROM pg_indexes WHERE indexname = 'IX_WfSteps_SearchWords'")
                ? null
                : Text.Of("search.notSetUpPostgreSql");

        public async Task<List<ArchiveRow>> FindAsync(ArchiveQuery query)
        {
            await using var command = Command("""
                SELECT s."Id", i."Id", i."RequestNumber", i."TemplateWorkflowId", i."TemplateWorkflowVersionId", s."TemplateWorkflowStepId",
                       t."Name", ts."Name", i."Status", s."CreatedAt", s."FieldValues"
                FROM "WorkflowSteps" s
                JOIN "WorkflowInstances" i      ON i."Id" = s."WorkflowInstanceId"
                JOIN "TemplateWorkflows" t      ON t."Id" = i."TemplateWorkflowId"
                JOIN "TemplateWorkflowSteps" ts ON ts."Id" = s."TemplateWorkflowStepId"
                WHERE "SearchWords"(s."SearchText") @@ to_tsquery('simple', public.unaccent('public.unaccent', @terms))
                  AND (@process IS NULL OR i."TemplateWorkflowId" = @process)
                  AND (@from IS NULL OR s."CreatedAt" >= @from)
                  AND (@until IS NULL OR s."CreatedAt" < @until)
                  AND (@readers IS NULL
                    OR i."InitiatorUserId" = ANY(@readers)
                    OR EXISTS (
                        SELECT 1 FROM "WorkflowSteps" acted
                        JOIN "WorkflowStepActions" a ON a."Id" = acted."WorkflowStepActionId"
                        WHERE acted."WorkflowInstanceId" = i."Id" AND a."ActorId" = ANY(@readers)))
                ORDER BY s."CreatedAt" DESC, s."Id"
                OFFSET @skip LIMIT @take
                """);
            command.Parameters.Add(new NpgsqlParameter("terms", NpgsqlDbType.Text) { Value = PostgreSqlEngine.Query(query.Words) });
            command.Parameters.Add(new NpgsqlParameter("process", NpgsqlDbType.Uuid) { Value = (object?)query.ProcessId ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("from", NpgsqlDbType.Timestamp) { Value = Time(query.From) });
            command.Parameters.Add(new NpgsqlParameter("until", NpgsqlDbType.Timestamp) { Value = Time(query.Until) });
            command.Parameters.Add(new NpgsqlParameter("readers", NpgsqlDbType.Array | NpgsqlDbType.Uuid) { Value = (object?)query.Readers?.ToArray() ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("skip", NpgsqlDbType.Integer) { Value = query.Skip });
            command.Parameters.Add(new NpgsqlParameter("take", NpgsqlDbType.Integer) { Value = query.Take });

            var rows = new List<ArchiveRow>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                rows.Add(new ArchiveRow(
                    reader.GetGuid(0), reader.GetGuid(1), reader.GetInt64(2), reader.GetGuid(3),
                    reader.IsDBNull(4) ? null : reader.GetGuid(4), reader.GetGuid(5),
                    reader.GetString(6), reader.GetString(7), reader.GetString(8), reader.GetDateTime(9),
                    reader.IsDBNull(10) ? null : reader.GetString(10)));
            }
            return rows;
        }

        private static object Time(DateTime? value) => value is DateTime t ? DateTime.SpecifyKind(t, DateTimeKind.Unspecified) : DBNull.Value;

        private async Task<bool> Exists(string sql)
        {
            await using var command = Command(sql);
            return await command.ExecuteScalarAsync() is not null;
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
