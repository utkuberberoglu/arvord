using App.Application.Features.Access;
using App.Domain.Entities;
using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Text.Json;

namespace App.Persistence.Interceptors
{
    /// <summary>
    /// The audit log's writer, the one place (user decision 2026-10-07): when a person's request saves a change to the
    /// administration - process design, lists, permissions, organization, delegations - one AuditLogs row per changed
    /// row is added to the same save, so a change that is undone takes its record with it. Background work (timers,
    /// schedules, start-up) has no person and is not recorded here; running processes have their own record
    /// (WorkflowStepActions). Values are recorded as they are (company data: user decision 2026-10-07, no masking);
    /// secrets and big contents are not recorded at all.
    /// </summary>
    public sealed class AuditDbContextInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
    {
        // The administration's tables (entity types); runtime and support tables are not here.
        private static readonly HashSet<Type> Audited =
        [
            typeof(TemplateWorkflow), typeof(TemplateWorkflowStep), typeof(TemplateWorkflowStepAction), typeof(TemplateWorkflowTransition),
            typeof(TemplateWorkflowField), typeof(TemplateWorkflowStepField), typeof(TemplateWorkflowVersion), typeof(TemplateWorkflowSchedule),
            typeof(TemplateWorkflowGroup), typeof(TemplateWorkflowRelation),
            typeof(Assignment), typeof(Assignee), typeof(Permission), typeof(Department), typeof(Position), typeof(User), typeof(Delegation),
            // Work tracking: a project's settings and the shared definitions. Tickets are not here: they keep their own history.
            typeof(Project), typeof(TicketSetup), typeof(TicketSetupType), typeof(TicketSetupField), typeof(ProjectBoardColumn), typeof(ProjectBoardColumnStatus),
            typeof(ProjectFeature), typeof(ProjectCategory), typeof(ProjectTemplate), typeof(ProjectTemplateType), typeof(ProjectTemplateFeature),
            typeof(TicketType), typeof(TicketPriority), typeof(TicketStatus), typeof(TicketWorkflow), typeof(TicketWorkflowTransition),
            typeof(TicketResolution), typeof(ProjectVersion), typeof(ProjectComponent),
            // The assistant's computers: paired, switched, given a model, removed.
            typeof(AssistantMachine),
            // The business calendar: its time zone, its working week, its holidays.
            typeof(BusinessCalendar), typeof(BusinessCalendarHour), typeof(BusinessCalendarHoliday),
            // The company's settings: its language, its code host.
            typeof(CompanySetting)
        ];

        // Never recorded: secrets (a person's sign-in columns - their changes are in SignInEvents), big contents, bookkeeping.
        private static readonly HashSet<string> Skipped =
            ["PasswordHash", "SecurityStamp", "AuthenticatorKey", "RecoveryCodes", "KeyHash", "CodeHostSecret", "Content", "CreatedAt", "UpdatedAt"];

        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            if (eventData.Context is DbContext context)
                Record(context, entry => entry.GetDatabaseValues(), () => context.Set<Actor>().Any(a => a.Id == currentUser.UserId));
            return base.SavingChanges(eventData, result);
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context is DbContext context && currentUser.UserId is Guid userId && Changed(context).Count > 0)
            {
                var stored = new Dictionary<EntityEntry, PropertyValues?>();
                foreach (var entry in Changed(context).Where(e => e.State == EntityState.Modified))
                    stored[entry] = await entry.GetDatabaseValuesAsync(cancellationToken);
                if (await context.Set<Actor>().AnyAsync(a => a.Id == userId, cancellationToken))
                    Record(context, entry => stored.GetValueOrDefault(entry), () => true);
            }
            return await base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private static List<EntityEntry> Changed(DbContext context) =>
            context.ChangeTracker.Entries()
                .Where(e => Audited.Contains(e.Metadata.ClrType) && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .ToList();

        // stored: the row as the database has it (a row read without tracking and updated has no original values).
        private void Record(DbContext context, Func<EntityEntry, PropertyValues?> stored, Func<bool> actorExists)
        {
            if (currentUser.UserId is not Guid actor)
                return;
            var changed = Changed(context);
            if (changed.Count == 0 || !actorExists())
                return;
            var now = DateTime.UtcNow;
            now = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc); // one save = one moment (datetime2(3))
            foreach (var entry in changed)
            {
                var operation = entry.State switch
                {
                    EntityState.Added => AuditOperation.Added,
                    EntityState.Deleted => AuditOperation.Deleted,
                    _ => AuditOperation.Modified
                };
                var key = entry.Metadata.FindPrimaryKey()!.Properties;
                var database = operation == AuditOperation.Modified ? stored(entry) : null;
                var changes = new Dictionary<string, object?[]>();
                foreach (var property in entry.Properties)
                {
                    var column = property.Metadata.GetColumnName();
                    if (Skipped.Contains(column))
                        continue;
                    var isKey = key.Contains(property.Metadata);
                    object? before = operation switch
                    {
                        AuditOperation.Added => null,
                        AuditOperation.Deleted => property.OriginalValue,
                        _ => database is null ? property.OriginalValue : database[property.Metadata]
                    };
                    object? after = operation == AuditOperation.Deleted ? null : property.CurrentValue;
                    if (operation == AuditOperation.Modified && Equals(before, after) && !(isKey && key.Count > 1))
                        continue;
                    if (isKey && key.Count == 1)
                        continue; // the row's Id is RowId
                    changes[column] = [Plain(before), Plain(after)];
                }
                if (operation == AuditOperation.Modified && changes.Keys.All(c => key.Any(k => k.GetColumnName() == c)))
                    continue; // nothing of it changed
                context.Add(new AuditLog
                {
                    Id = Guid.NewGuid(),
                    Actorid = actor,
                    Createdat = now,
                    Tablename = entry.Metadata.GetTableName() ?? entry.Metadata.ClrType.Name,
                    Rowid = (Guid)entry.Property(key[0].Name).CurrentValue!,
                    Operation = operation,
                    Changes = changes.Count == 0 ? null : JsonSerializer.Serialize(changes)
                });
            }
        }

        // A value as JSON shows it: enums by name, times as UTC.
        private static object? Plain(object? value) => value switch
        {
            Enum e => e.ToString(),
            DateTime d => DateTime.SpecifyKind(d, DateTimeKind.Utc),
            _ => value
        };
    }
}
