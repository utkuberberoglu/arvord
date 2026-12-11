using App.Application.Contracts.Persistence;
using App.Domain.Entities;
using App.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence.Repositories.Projects
{
    public class ProjectTicketRepository(AppDbContext context) : GenericRepository<ProjectTicket>(context), IProjectTicketRepository
    {
        // One statement, the rank column only: a ticket being edited by someone else at the same moment keeps their change.
        // Written once for every database: MERGE is the one join-update both have (each one's own UPDATE ... FROM differs),
        // and it orders the project's tickets once, not once per ticket.
        public Task RenumberAsync(Guid projectId, long step) =>
            context.Database.ExecuteSqlInterpolatedAsync($"""
                MERGE INTO "ProjectTickets" t
                USING (SELECT "Id", ROW_NUMBER() OVER (ORDER BY CASE WHEN "BacklogRank" IS NULL THEN 1 ELSE 0 END, "BacklogRank", "Number") AS "Place"
                       FROM "ProjectTickets" WHERE "ProjectId" = {projectId}) o
                ON t."Id" = o."Id"
                WHEN MATCHED THEN UPDATE SET "BacklogRank" = o."Place" * {step};
                """);
    }
}
