using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Access;
using App.Application.Features.Assignments;
using App.Application.Features.Engine;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Sdk;
using Microsoft.Extensions.Logging;
using System.Net;

namespace App.Application.Features.DataLists
{
    /// <summary>A list page in the caller's menu (SDK 1.14 [DataList]), in its process's menu group (null: none).</summary>
    public record DataListMenuDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public Guid? GroupId { get; set; }
    }

    /// <summary>
    /// A list page: its columns and filters as the process declares them, and the rows its code read from the tables
    /// (Rows: each with an id, hasChildren when it opens - a tree). Parent: the row these rows are under (null: the top).
    /// </summary>
    public record DataListDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        /// <summary>Its process's menu group name (the page's eyebrow; null: none).</summary>
        public string? Group { get; set; }
        public List<string> Columns { get; set; } = new();
        public List<string> Labels { get; set; } = new();
        public List<string> Filters { get; set; } = new();
        public string? Filter { get; set; }
        public Guid? Parent { get; set; }
        public object? Rows { get; set; }
        /// <summary>The buttons on each row (the processes the viewer may start), each filling the start form from the row.</summary>
        public List<DataListActionDto> Actions { get; set; } = new();
        /// <summary>The file formats the list can be downloaded in (the registered exporters).</summary>
        public List<string> ExportFormats { get; set; } = new();
    }

    /// <summary>
    /// A row's button: start ProcessId with its start form filled - each Fill takes the row's From property (as the columns
    /// are read) into FieldId (a table's: ColumnId, one row). When: a row's yes/no property; shown only where it is true.
    /// </summary>
    public record DataListActionDto
    {
        public string Label { get; set; } = string.Empty;
        public Guid ProcessId { get; set; }
        public string? When { get; set; }
        public List<DataListFillDto> Fills { get; set; } = new();
    }

    public record DataListFillDto
    {
        public Guid FieldId { get; set; }
        public Guid? ColumnId { get; set; }
        public string From { get; set; } = string.Empty;
    }

    public interface IDataListService
    {
        /// <summary>The list pages the person may open, for the menu.</summary>
        /// <summary>mayStart: the processes the caller may start (IStartAccess; the menu has asked once for all).</summary>
        Task<List<DataListMenuDto>> MenuAsync(User user, bool isAdmin, IReadOnlySet<Guid> mayStart);

        /// <summary>A list's rows (the top, or under a row) for the caller.</summary>
        Task<ServiceResult<DataListDto>> GetAsync(Guid listId, string? filter, string? query, Guid? parent);
    }

    /// <summary>
    /// The process's list pages (SDK 1.14): found in the process code, shown to whoever may start the process that
    /// declares them and to administrators (no other rule: the process's start list is the list's), answered by the
    /// process's code, read only. The one place for who sees a list.
    /// </summary>
    public sealed class DataListService(
        IProcessCatalog catalog,
        ICurrentUser currentUser,
        IUserRepository userRepository,
        IPositionRepository positionRepository,
        IDepartmentRepository departmentRepository,
        ITemplateWorkflowRepository templateRepository,
        IPermissionResolver permissionResolver,
        IStartAccess startAccess,
        IGenericRepository<TemplateWorkflowGroup> groupRepository,
        App.Application.Features.ProcessStart.IProcessStartService processStart,
        IEnumerable<App.Application.Features.Reports.IReportExporter> exporters,
        IProcessDataStore dataStore,
        IProductTables tables,
        ITaskPeople taskPeople,
        ILogger<DataListService> logger) : IDataListService
    {
        public async Task<List<DataListMenuDto>> MenuAsync(User user, bool isAdmin, IReadOnlySet<Guid> mayStart)
        {
            var menu = new List<DataListMenuDto>();
            foreach (var (code, id, list) in Lists())
                if (await OpensAsync(code, user.Id, isAdmin, mayStart) is { } template)
                    menu.Add(new DataListMenuDto { Id = id, Title = list.Attribute.Title, GroupId = template.Groupid });
            return menu.OrderBy(m => m.Title).ToList();
        }

        public async Task<ServiceResult<DataListDto>> GetAsync(Guid listId, string? filter, string? query, Guid? parent)
        {
            var user = currentUser.UserId is Guid id ? await userRepository.GetByIdAsync(id) : null;
            if (user is null || user.Isdeleted)
                return ServiceResult<DataListDto>.Fail(Text.Of("common.signIn"), HttpStatusCode.Forbidden);
            var found = Lists().FirstOrDefault(l => l.Id == listId);
            if (found.Code is null)
                return ServiceResult<DataListDto>.Fail(Text.Of("dataLists.listNotFound"), HttpStatusCode.NotFound);
            var (code, _, list) = found;
            var isAdmin = (await permissionResolver.LoadAsync()).Has(user, PermissionCodes.Admin);
            if (await OpensAsync(code, user.Id, isAdmin) is not { } template)
                return ServiceResult<DataListDto>.Fail(Text.Of("dataLists.mayNotOpen"), HttpStatusCode.Forbidden);

            var attribute = list.Attribute;
            var filters = Split(attribute.Filters);
            var chosen = filters.FirstOrDefault(f => f.Equals(filter, StringComparison.OrdinalIgnoreCase)) ?? filters.FirstOrDefault();
            var args = new Dictionary<string, object?>
            {
                ["filter"] = chosen,
                ["q"] = string.IsNullOrWhiteSpace(query) ? null : query.Trim(),
                ["parent"] = parent?.ToString()
            };
            var organization = new OrganizationView(await userRepository.GetAllAsync(), await positionRepository.GetAllAsync(), await departmentRepository.GetAllAsync());
            var person = organization.Describe(user);
            var context = new FlowContext(Guid.Empty, code.TemplateId, Guid.Empty, null, person, person, DateTime.UtcNow, organization,
                dataStore.For(code, canWrite: false), tables, taskPeople, CancellationToken.None);
            var request = Activator.CreateInstance(typeof(CommandRequest<>).MakeGenericType(code.FormType!),
                Activator.CreateInstance(code.FormType!), context, args)!;
            var (answer, failure) = ProcessCodeGuard.Invoke(code, list.Method, request, listId, logger);
            if (failure is not null)
                return ServiceResult<DataListDto>.Fail(failure, HttpStatusCode.Conflict);
            if (answer is CommandResult result)
            {
                if (result.Failed)
                    return ServiceResult<DataListDto>.Fail(result.Message ?? Text.Of("dataLists.couldNotRead"));
                answer = result.Data;
            }
            var columns = Split(attribute.Columns);
            var labels = Split(attribute.Labels);
            // A button only for a process the viewer may start now (the one rule: IProcessStartService.RowButtonsAsync).
            var actions = await processStart.RowButtonsAsync(list.Actions, user.Id);
            return ServiceResult<DataListDto>.Success(new DataListDto
            {
                Id = listId,
                Title = attribute.Title,
                Group = template.Groupid is Guid group ? (await groupRepository.GetByIdAsync(group))?.Name : null,
                Columns = columns,
                Labels = columns.Select((c, i) => i < labels.Count ? labels[i] : c).ToList(),
                Filters = filters,
                Filter = chosen,
                Parent = parent,
                Rows = answer,
                Actions = actions,
                ExportFormats = exporters.Select(e => e.Format).ToList()
            });
        }

        // Every list of every process whose code runs.
        private IEnumerable<(CompiledProcess Code, Guid Id, ProcessList List)> Lists() =>
            catalog.Processes.Where(p => p.Problems.Count == 0 && p.FormType is not null)
                .SelectMany(p => p.Lists.Select(l => (p, l.Key, l.Value)));

        // The list's rule: its process is in use, and the person may start it or is an administrator. The process, when it opens.
        // mayStart: the processes the person may start, when already known.
        private async Task<TemplateWorkflow?> OpensAsync(CompiledProcess code, Guid userId, bool isAdmin, IReadOnlySet<Guid>? mayStart = null)
        {
            var template = await templateRepository.GetByIdAsync(code.TemplateId);
            if (template is null || template.Isdeleted)
                return null;
            return isAdmin || (mayStart?.Contains(code.TemplateId) ?? await startAccess.CanStartAsync(code.TemplateId, userId)) ? template : null;
        }

        private static List<string> Split(string text) =>
            text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }
}
