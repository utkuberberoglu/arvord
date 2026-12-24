using App.Application.Texts;
using App.Application.Features.Search;
using App.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Data.Common;

namespace App.Persistence.Engines.SqlServer
{
    /// <summary>
    /// Search on SQL Server: the full-text index on WorkflowSteps.SearchText (made at start: SqlServerEngine.EnsureSearch), an inverted
    /// index, so the cost follows the number of matching steps, not the table size. No LIKE fallback: without
    /// the index the search says so. A PostgreSQL provider would do the same over a tsvector column.
    /// </summary>
    public sealed class SqlServerArchiveSearch(AppDbContext db) : IArchiveSearch
    {
        // Without a process or date filter only the best-ranked candidates are taken (a very common word
        // would otherwise make the server collect millions of matches before sorting by date).
        private const int UnfilteredCandidates = 5000;

        public async Task<string?> UnavailableReasonAsync()
        {
            await using var command = Command(
                "SELECT CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int) * " +
                "(SELECT COUNT(*) FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID(N'dbo.WorkflowSteps'))");
            var ready = Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
            return ready
                ? null
                : Text.Of("search.notSetUpSqlServer");
        }

        public async Task<List<ArchiveRow>> FindAsync(ArchiveQuery query)
        {
            // Every word must appear as a word start: "leave*" AND "holiday*". Words are letters and digits only.
            var terms = string.Join(" AND ", query.Words.Select(w => $"\"{w}*\""));
            var filtered = query.ProcessId is not null || query.From is not null || query.Until is not null;
            var source = filtered
                ? "CONTAINSTABLE(dbo.WorkflowSteps, SearchText, @terms)"
                : $"CONTAINSTABLE(dbo.WorkflowSteps, SearchText, @terms, {UnfilteredCandidates})";

            await using var command = Command($"""
                SELECT s.Id, i.Id, i.RequestNumber, i.TemplateWorkflowId, i.TemplateWorkflowVersionId, s.TemplateWorkflowStepId,
                       t.Name, ts.Name, i.Status, s.CreatedAt, s.FieldValues
                FROM {source} AS ft
                JOIN dbo.WorkflowSteps s          ON s.Id = ft.[KEY]
                JOIN dbo.WorkflowInstances i      ON i.Id = s.WorkflowInstanceId
                JOIN dbo.TemplateWorkflows t      ON t.Id = i.TemplateWorkflowId
                JOIN dbo.TemplateWorkflowSteps ts ON ts.Id = s.TemplateWorkflowStepId
                WHERE (@process IS NULL OR i.TemplateWorkflowId = @process)
                  AND (@from IS NULL OR s.CreatedAt >= @from)
                  AND (@until IS NULL OR s.CreatedAt < @until)
                  AND (@readers IS NULL
                    OR i.InitiatorUserId IN (SELECT TRY_CONVERT(UNIQUEIDENTIFIER, value) FROM STRING_SPLIT(@readers, ','))
                    OR EXISTS (
                        SELECT 1 FROM dbo.WorkflowSteps acted
                        JOIN dbo.WorkflowStepActions a ON a.Id = acted.WorkflowStepActionId
                        WHERE acted.WorkflowInstanceId = i.Id
                          AND a.ActorId IN (SELECT TRY_CONVERT(UNIQUEIDENTIFIER, value) FROM STRING_SPLIT(@readers, ','))))
                ORDER BY s.CreatedAt DESC, s.Id
                OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY
                """);
            Parameter(command, "terms", terms, DbType.String);
            Parameter(command, "process", query.ProcessId, DbType.Guid);
            Parameter(command, "from", query.From, DbType.DateTime2);
            Parameter(command, "until", query.Until, DbType.DateTime2);
            Parameter(command, "readers", query.Readers is null ? null : string.Join(',', query.Readers), DbType.String);
            Parameter(command, "skip", query.Skip, DbType.Int32);
            Parameter(command, "take", query.Take, DbType.Int32);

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
