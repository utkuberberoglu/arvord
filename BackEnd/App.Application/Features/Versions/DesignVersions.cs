using App.Application.Texts;
using App.Application.Contracts.Persistence;
using App.Application.Features.Engine;
using App.Application.Features.Pages;
using App.Application.Features.Processes;
using App.Domain.Entities;
using App.Domain.Enums;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace App.Application.Features.Versions
{
    // ---- What a version holds (TemplateWorkflowVersions.Content) ------------------------------------

    /// <summary>
    /// A saved design (v1, v2…): everything a request runs on — steps, actions, paths, assignee targets,
    /// fields, step modes and pages (html, css). Process code (C#, page.js) is not in it: it is one code base
    /// tied to these GUIDs. Only grows (old versions must stay readable).
    /// </summary>
    public sealed record VersionContent
    {
        public List<VersionStep> Steps { get; init; } = new();
        public List<VersionPath> Paths { get; init; } = new();
        public List<VersionField> Fields { get; init; } = new();
        /// <summary>Each page once: a step's own page (Step set) or the process's shared page (Step null).</summary>
        public List<VersionPage> Pages { get; init; } = new();

        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        public static VersionContent Parse(string json) => JsonSerializer.Deserialize<VersionContent>(json, Json) ?? new();

        /// <summary>The design as it is now (the designer's tables and the page folders).</summary>
        public static VersionContent Of(TemplateWorkflow design, IPageStore pages) => new()
        {
            Steps = design.TemplateWorkflowSteps.OrderBy(s => s.Sortorder).ThenBy(s => s.Id).Select(s => new VersionStep
            {
                Id = s.Id,
                Name = s.Name,
                Type = s.Steptype,
                SortOrder = s.Sortorder,
                TimerMinutes = s.Timerminutes,
                TimerActionId = s.Timeractionid,
                TimerCounts = s.Timercounts == App.Domain.Enums.TimerCounts.Clock ? null : s.Timercounts.ToString(),
                Actions = s.TemplateWorkflowStepActions.OrderBy(a => a.Sortorder).ThenBy(a => a.Id).Select(a => new VersionAction
                {
                    Id = a.Id,
                    Name = a.Actionname,
                    SortOrder = a.Sortorder,
                    HideOnFirstVisit = a.Hideonfirstvisit,
                    HideOnRevisit = a.Hideonrevisit
                }).ToList(),
                Assignees = s.Assignees.OrderBy(a => a.Id).Select(a => new VersionAssignee
                {
                    Id = a.Id,
                    Type = a.Assigneetype,
                    UserId = a.Userid,
                    PositionId = a.Positionid,
                    DepartmentId = a.Departmentid,
                    IsExcluded = a.Isexcluded
                }).ToList(),
                // No watchers: not written at all, so a design saved before watchers existed still reads as the same.
                Watchers = s.Watchers.Count == 0 ? null : s.Watchers.OrderBy(w => w.Id).Select(w => new VersionAssignee
                {
                    Id = w.Id,
                    Type = w.Assigneetype,
                    UserId = w.Userid,
                    PositionId = w.Positionid,
                    DepartmentId = w.Departmentid,
                    IsExcluded = w.Isexcluded
                }).ToList(),
                Modes = s.TemplateWorkflowStepFields.OrderBy(m => m.Templateworkflowfieldid)
                    .Select(m => new VersionMode { FieldId = m.Templateworkflowfieldid, Mode = m.Mode }).ToList(),
                // No sub-processes: not written at all, so a design saved before they existed still reads as the same.
                SubProcesses = s.TemplateWorkflowRelations.Count == 0 ? null : s.TemplateWorkflowRelations.OrderBy(r => r.Id)
                    .Select(r => new VersionSubProcess { Id = r.Id, ProcessId = r.Childtemplateworkflowid, StartActionId = r.Startactionid }).ToList(),
                SubProcessesDoneActionId = s.Subprocessesdoneactionid
            }).ToList(),
            Paths = design.TemplateWorkflowSteps.SelectMany(s => s.TemplateWorkflowTransitionFromSteps).OrderBy(t => t.Id)
                .Select(t => new VersionPath { Id = t.Id, From = t.Fromstepid, To = t.Tostepid, ActionId = t.Templateworkflowstepactionid })
                .ToList(),
            Fields = design.TemplateWorkflowFields.Where(f => !f.Isdeleted).OrderBy(f => f.Sortorder).ThenBy(f => f.Id).Select(f => new VersionField
            {
                Id = f.Id,
                ParentId = f.Parentfieldid,
                Code = f.Code,
                Label = f.Label,
                DataType = f.Datatype,
                SortOrder = f.Sortorder
            }).ToList(),
            Pages = new Guid?[] { null }.Concat(design.TemplateWorkflowSteps.OrderBy(s => s.Sortorder).Select(s => (Guid?)s.Id))
                .Select(step => (step, page: pages.Exact(design.Id, step)))
                .Where(p => p.page is not null)
                .Select(p => new VersionPage
                {
                    Step = p.step,
                    Html = p.page!.Html,
                    Css = p.page.HasStyle ? pages.ReadText(p.page, "page.css") : null
                }).ToList()
        };

        /// <summary>
        /// The design as entities, the same shape the designer's tables give (GetDesignAsync), so the engine,
        /// the page rules and the assignment rule run on a version unchanged. Name and the live flags come
        /// from the process itself (a rename shows everywhere).
        /// </summary>
        public TemplateWorkflow ToTemplate(TemplateWorkflow process)
        {
            var template = new TemplateWorkflow
            {
                Id = process.Id,
                Name = process.Name,
                Status = process.Status,
                Isdeleted = process.Isdeleted,
                Isreport = process.Isreport,
                Isbackground = process.Isbackground,
                Createdat = process.Createdat,
                Updatedat = process.Updatedat
            };
            var steps = new Dictionary<Guid, TemplateWorkflowStep>();
            var actions = new Dictionary<Guid, TemplateWorkflowStepAction>();
            foreach (var s in Steps)
            {
                var step = new TemplateWorkflowStep
                {
                    Id = s.Id, Templateworkflowid = template.Id, Name = s.Name, Steptype = s.Type,
                    Sortorder = s.SortOrder, Timerminutes = s.TimerMinutes, Timeractionid = s.TimerActionId, TemplateWorkflow = template,
                    Timercounts = Enum.TryParse<App.Domain.Enums.TimerCounts>(s.TimerCounts, out var counts) ? counts : App.Domain.Enums.TimerCounts.Clock
                };
                foreach (var a in s.Actions)
                {
                    var action = new TemplateWorkflowStepAction
                    {
                        Id = a.Id, Templateworkflowstepid = s.Id, Actionname = a.Name, Sortorder = a.SortOrder,
                        Hideonfirstvisit = a.HideOnFirstVisit, Hideonrevisit = a.HideOnRevisit, TemplateWorkflowStep = step
                    };
                    step.TemplateWorkflowStepActions.Add(action);
                    actions[a.Id] = action;
                }
                step.Assignment = AssignmentOf(s.Assignees);
                step.WatchAssignment = AssignmentOf(s.Watchers ?? []);
                foreach (var m in s.Modes)
                    step.TemplateWorkflowStepFields.Add(new TemplateWorkflowStepField
                    {
                        Templateworkflowstepid = s.Id, Templateworkflowfieldid = m.FieldId, Mode = m.Mode, TemplateWorkflowStep = step
                    });
                foreach (var r in s.SubProcesses ?? [])
                    step.TemplateWorkflowRelations.Add(new TemplateWorkflowRelation
                    {
                        Id = r.Id, Parenttemplateworkflowstepid = s.Id, Childtemplateworkflowid = r.ProcessId, Startactionid = r.StartActionId,
                        ParentStep = step
                    });
                step.Subprocessesdoneactionid = s.SubProcessesDoneActionId;
                template.TemplateWorkflowSteps.Add(step);
                steps[s.Id] = step;
            }
            foreach (var p in Paths.Where(p => steps.ContainsKey(p.From) && steps.ContainsKey(p.To)))
            {
                var path = new TemplateWorkflowTransition
                {
                    Id = p.Id, Fromstepid = p.From, Tostepid = p.To, Templateworkflowstepactionid = p.ActionId,
                    FromStep = steps[p.From], ToStep = steps[p.To],
                    TemplateWorkflowStepAction = p.ActionId is Guid actionId ? actions.GetValueOrDefault(actionId) : null
                };
                steps[p.From].TemplateWorkflowTransitionFromSteps.Add(path);
                steps[p.To].TemplateWorkflowTransitionToSteps.Add(path);
            }
            foreach (var f in Fields)
                template.TemplateWorkflowFields.Add(new TemplateWorkflowField
                {
                    Id = f.Id, Templateworkflowid = template.Id, Parentfieldid = f.ParentId, Code = f.Code,
                    Label = f.Label, Datatype = f.DataType, Sortorder = f.SortOrder, Isdeleted = false
                });
            return template;
        }

        // A list of the version as the assignment the design would have (in memory; none when empty).
        private static Assignment? AssignmentOf(IReadOnlyList<VersionAssignee> members) => members.Count == 0 ? null : new Assignment
        {
            Assignees = members.Select(m => new Assignee
            {
                Id = m.Id, Assigneetype = m.Type, Userid = m.UserId, Positionid = m.PositionId, Departmentid = m.DepartmentId,
                Isexcluded = m.IsExcluded
            }).ToList()
        };
    }

    public sealed record VersionStep
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Type { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        /// <summary>The step's timer (null when none; not written, so versions without one read the same).</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? TimerMinutes { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? TimerActionId { get; init; }
        /// <summary>What the timer counts when it is not the clock ("WorkingTime", 2026-11-15); null - the clock - is not written, so versions before it read the same.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TimerCounts { get; init; }
        public List<VersionAction> Actions { get; init; } = new();
        public List<VersionAssignee> Assignees { get; init; } = new();
        /// <summary>Who watches the step (same target shape); null when none, so older versions read the same.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<VersionAssignee>? Watchers { get; init; }
        public List<VersionMode> Modes { get; init; } = new();
        /// <summary>The processes the step starts as sub-processes (2026-10-12); null when none, so older versions read the same.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<VersionSubProcess>? SubProcesses { get; init; }
        /// <summary>The action the step takes by itself once its sub-processes have all finished (2026-11-15); null - a person acts - is not written.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? SubProcessesDoneActionId { get; init; }
    }

    /// <summary>"This step starts that process" (TemplateWorkflowRelations): Id is the row's, process code is tied to it ([SubProcess]).</summary>
    public sealed record VersionSubProcess
    {
        public Guid Id { get; init; }
        public Guid ProcessId { get; init; }
        /// <summary>The started process's start action (2026-11-15); null - its start's one action - is not written.</summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Guid? StartActionId { get; init; }
    }

    public sealed record VersionAction
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public int SortOrder { get; init; }
        public bool HideOnFirstVisit { get; init; }
        public bool HideOnRevisit { get; init; }
    }

    public sealed record VersionAssignee
    {
        public Guid Id { get; init; }
        public string Type { get; init; } = string.Empty;
        public Guid? UserId { get; init; }
        public Guid? PositionId { get; init; }
        public Guid? DepartmentId { get; init; }
        /// <summary>The target's people are left out (since 2026-10-04; older versions read false).</summary>
        public bool IsExcluded { get; init; }
    }

    public sealed record VersionMode
    {
        public Guid FieldId { get; init; }
        public string Mode { get; init; } = string.Empty;
    }

    public sealed record VersionPath
    {
        public Guid Id { get; init; }
        public Guid From { get; init; }
        public Guid To { get; init; }
        public Guid? ActionId { get; init; }
    }

    public sealed record VersionField
    {
        public Guid Id { get; init; }
        public Guid? ParentId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string DataType { get; init; } = string.Empty;
        public int SortOrder { get; init; }
    }

    public sealed record VersionPage
    {
        public Guid? Step { get; init; }
        public string? Html { get; init; }
        public string? Css { get; init; }
    }

    // ---- The design a request runs on ------------------------------------------------------------

    /// <summary>
    /// The design a screen or the engine works with: a version's (a request runs on the version it started on)
    /// or, for a request from before versions, the designer's live one.
    /// </summary>
    public sealed class ProcessDesign(TemplateWorkflow template, TemplateWorkflowVersion? version, IReadOnlyList<VersionPage> pages)
    {
        public TemplateWorkflow Template => template;
        public TemplateWorkflowVersion? Version => version;

        /// <summary>"v3" (null: before versions).</summary>
        public string? Label => version is null ? null : VersionLabel(version.Number);

        public static string VersionLabel(int number) => $"v{number}";

        /// <summary>
        /// The step's page: its own, else the shared one. Html and css come from the version; the script is
        /// process code (not versioned) and is served from the page folder — only while the step can still be
        /// filled in (withScript), never for a submitted step.
        /// </summary>
        public PageParts Page(Guid stepId, IPageStore live, bool withScript)
        {
            var source = live.Find(template.Id, stepId);
            var script = withScript ? source?.ScriptUrl : null;
            if (version is null)
                return new PageParts(source?.Html, source?.StyleUrl, script);
            var page = pages.FirstOrDefault(p => p.Step == stepId) ?? pages.FirstOrDefault(p => p.Step is null);
            return new PageParts(page?.Html, page?.Css is null ? null : StyleUrl(version.Id, page.Step), script);
        }

        /// <summary>Where the browser gets a version's page.css (VersionsController); step null: the shared page.</summary>
        public static string StyleUrl(Guid versionId, Guid? step) => $"/api/Versions/{versionId}/Pages/{step?.ToString("D") ?? "shared"}/page.css";
    }

    // ---- Saving versions, the process's state, loading ----------------------------------------------

    /// <summary>
    /// A process's state as every screen shows it (one place: <see cref="IDesignVersions.StateOf"/>): whether it
    /// takes new requests, the version they start on, the latest version, and whether the design has changes
    /// not saved as a version.
    /// </summary>
    public record ProcessStateDto
    {
        /// <summary>OnDesign, Active or Passive (TemplateStatus).</summary>
        public string Status { get; set; } = string.Empty;
        /// <summary>The version chosen for new requests ("v2"; null: none yet). Passive keeps it.</summary>
        public string? CurrentVersion { get; set; }
        /// <summary>The newest saved version ("v3"; null: none).</summary>
        public string? LatestVersion { get; set; }
        /// <summary>The design differs from the latest version (or there is none): Save version makes a new one.</summary>
        public bool HasUnversionedChanges { get; set; }
    }

    public sealed record VersionDto
    {
        public Guid Id { get; set; }
        /// <summary>"v1", "v2"…</summary>
        public string Label { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        /// <summary>Chosen for new requests (one at most per process); they start on it while the process is Active.</summary>
        public bool IsActive { get; set; }
        /// <summary>Requests started on this version: still running, and finished (completed or cancelled).</summary>
        public int RunningCount { get; set; }
        public int FinishedCount { get; set; }
    }

    public interface IDesignVersions
    {
        /// <summary>
        /// The design as it is now becomes a version: a new one (v N+1), or the latest when nothing changed
        /// since it. It is not chosen: new requests keep starting where they did (SetStateAsync chooses). Saved here.
        /// </summary>
        Task<TemplateWorkflowVersion> SaveVersionAsync(Guid templateId);

        /// <summary>The version new requests start on: the chosen one while the process is Active, else null.</summary>
        Task<ProcessDesign?> ActiveAsync(Guid templateId);

        /// <summary>The design the request runs on: the version it started on, or the live design before versions.</summary>
        Task<ProcessDesign?> OfInstanceAsync(Guid templateId, Guid? versionId);

        /// <summary>A step as the request's design has it (its assignee targets, its name), or null.</summary>
        Task<TemplateWorkflowStep?> StepAsync(WorkflowInstance instance, Guid stepId);

        Task<TemplateWorkflowVersion?> FindAsync(Guid versionId);

        Task<List<VersionDto>> ListAsync(Guid templateId);

        /// <summary>
        /// The one place a process's state changes: Active (with the version, or the chosen one kept), or Passive
        /// (the chosen version stays). Never back to OnDesign. Answers the problem, or null when done.
        /// </summary>
        Task<string?> SetStateAsync(Guid templateId, TemplateStatus status, Guid? versionId);

        /// <summary>The chosen version's label ("v2"), or null when none is chosen yet.</summary>
        string? CurrentLabelOf(Guid templateId);

        /// <summary>The newest saved version's label ("v3"), or null when none is saved.</summary>
        string? LatestLabelOf(Guid templateId);

        /// <summary>The process's state; design as the designer has it now (compared with the latest version).</summary>
        ProcessStateDto StateOf(TemplateWorkflow design);

        /// <summary>The label of a version that holds this step, action or path ("v2"), or null.</summary>
        string? HolderOf(Guid templateId, Guid elementId);

        /// <summary>Live processes from before versions get their v1, chosen (once, at start-up).</summary>
        Task<List<string>> EnsureFirstVersionsAsync();
    }

    /// <summary>
    /// A saved version's content, read from its JSON once for the whole process (performance review, 2026-10-29): a version
    /// never changes and its content is records only read, so every request shares the same one. Only the most recently
    /// used are kept (Cache:Versions; found by the memory tests, 2026-11-05: every version ever opened stayed until the API
    /// stopped, so the memory grew with the versions); one that went is read again from its row.
    /// </summary>
    public sealed class ParsedVersions(Microsoft.Extensions.Options.IOptions<App.Domain.Options.CacheOption> options)
    {
        private sealed class Entry(VersionContent content)
        {
            public VersionContent Content { get; } = content;
            public long Used;
        }

        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, Entry> contents = new();
        private readonly object trimming = new();
        private long clock;

        public VersionContent Of(TemplateWorkflowVersion version)
        {
            var entry = contents.GetOrAdd(version.Id, _ => new Entry(VersionContent.Parse(version.Content)));
            Volatile.Write(ref entry.Used, Interlocked.Increment(ref clock));
            var limit = Math.Max(1, options.Value.Versions);
            if (contents.Count > limit)
                Trim(limit);
            return entry.Content;
        }

        // The least recently used go - a tenth more than needed, so it is rare; one request trims at a time.
        private void Trim(int limit)
        {
            lock (trimming)
            {
                var excess = contents.Count - limit;
                if (excess <= 0)
                    return;
                foreach (var old in contents.OrderBy(e => Volatile.Read(ref e.Value.Used)).Take(excess + limit / 10).ToList())
                    contents.TryRemove(old.Key, out _);
            }
        }
    }

    public class DesignVersions(
        IGenericRepository<TemplateWorkflowVersion> versionRepository,
        ITemplateWorkflowRepository templateRepository,
        IPageStore pages,
        IProcessDataStore database,
        IUnitOfWork unitOfWork,
        ParsedVersions parsed) : IDesignVersions
    {
        // A version never changes: within one request each is read and built once.
        private readonly Dictionary<Guid, (TemplateWorkflowVersion Version, VersionContent Content)> loaded = new();
        private readonly Dictionary<(Guid Template, Guid? Version), ProcessDesign?> designs = new();

        public async Task<TemplateWorkflowVersion> SaveVersionAsync(Guid templateId)
        {
            var design = (await templateRepository.GetDesignAsync(templateId))!;
            var content = VersionContent.Of(design, pages).ToJson();
            var latest = versionRepository.Where(v => v.Templateworkflowid == templateId).OrderByDescending(v => v.Number).FirstOrDefault();
            var version = latest is not null && latest.Content == content ? latest : new TemplateWorkflowVersion
            {
                Id = Guid.NewGuid(),
                Templateworkflowid = templateId,
                Number = (latest?.Number ?? 0) + 1,
                Content = content,
                Createdat = DateTime.UtcNow
            };
            if (version != latest)
            {
                await versionRepository.AddAsync(version);
                await unitOfWork.SaveChangesAsync();
            }
            return version;
        }

        public async Task<ProcessDesign?> ActiveAsync(Guid templateId)
        {
            var process = await templateRepository.GetByIdAsync(templateId);
            if (process is null || process.Status != TemplateStatus.Active)
                return null;
            var chosen = versionRepository.Where(v => v.Templateworkflowid == templateId && v.Isactive).Select(v => (Guid?)v.Id).FirstOrDefault();
            return chosen is Guid versionId ? await DesignAsync(process, versionId) : null;
        }

        public async Task<ProcessDesign?> OfInstanceAsync(Guid templateId, Guid? versionId)
        {
            if (designs.TryGetValue((templateId, versionId), out var known))
                return known;
            ProcessDesign? design;
            if (versionId is Guid id)
                design = await templateRepository.GetByIdAsync(templateId) is { } process ? await DesignAsync(process, id) : null;
            else
                design = await templateRepository.GetDesignAsync(templateId) is { } live ? new ProcessDesign(live, null, []) : null;
            return designs[(templateId, versionId)] = design;
        }

        public async Task<TemplateWorkflowStep?> StepAsync(WorkflowInstance instance, Guid stepId) =>
            (await OfInstanceAsync(instance.Templateworkflowid, instance.Templateworkflowversionid))?
                .Template.TemplateWorkflowSteps.FirstOrDefault(s => s.Id == stepId);

        public async Task<TemplateWorkflowVersion?> FindAsync(Guid versionId) => (await LoadAsync(versionId))?.Version;

        public Task<List<VersionDto>> ListAsync(Guid templateId) =>
            Task.FromResult(versionRepository.Where(v => v.Templateworkflowid == templateId)
                .OrderByDescending(v => v.Number)
                .Select(v => new { v.Id, v.Number, v.Createdat, v.Isactive })
                .AsEnumerable()
                .Select(v => new VersionDto
                {
                    Id = v.Id,
                    Label = ProcessDesign.VersionLabel(v.Number),
                    CreatedAt = v.Createdat,
                    IsActive = v.Isactive
                })
                .ToList());

        public async Task<string?> SetStateAsync(Guid templateId, TemplateStatus status, Guid? versionId)
        {
            if (await templateRepository.GetByIdAsync(templateId) is not { } process)
                return Text.Of("common.processNotFound");
            TemplateWorkflowVersion? version = null;
            if (versionId is Guid id && (version = versionRepository.Where(v => v.Id == id && v.Templateworkflowid == templateId).FirstOrDefault()) is null)
                return Text.Of("versions.notThisProcess");
            version ??= versionRepository.Where(v => v.Templateworkflowid == templateId && v.Isactive).FirstOrDefault();
            switch (status)
            {
                case TemplateStatus.OnDesign when process.Status != TemplateStatus.OnDesign:
                    return Text.Of("versions.noBackToDesign");
                case TemplateStatus.OnDesign:
                    return null;
                case TemplateStatus.Active when version is null:
                    return Text.Of("versions.saveVersionFirst");
                case TemplateStatus.Passive when process.Status == TemplateStatus.OnDesign:
                    return Text.Of("versions.notLiveYet");
            }
            await ChooseAsync(process, version, status);
            return null;
        }

        public string? CurrentLabelOf(Guid templateId) => LabelOf(templateId, chosen: true);

        public string? LatestLabelOf(Guid templateId) => LabelOf(templateId, chosen: false);

        public ProcessStateDto StateOf(TemplateWorkflow design) => new()
        {
            Status = design.Status.ToString(),
            CurrentVersion = CurrentLabelOf(design.Id),
            LatestVersion = LatestLabelOf(design.Id),
            HasUnversionedChanges = versionRepository.Where(v => v.Templateworkflowid == design.Id)
                .OrderByDescending(v => v.Number).Select(v => v.Content).FirstOrDefault() != VersionContent.Of(design, pages).ToJson()
        };

        // The chosen version's label, or the newest one's.
        private string? LabelOf(Guid templateId, bool chosen) =>
            versionRepository.Where(v => v.Templateworkflowid == templateId && (!chosen || v.Isactive))
                .OrderByDescending(v => v.Number).Select(v => (int?)v.Number).FirstOrDefault() is int n
                ? ProcessDesign.VersionLabel(n)
                : null;

        public string? HolderOf(Guid templateId, Guid elementId)
        {
            var text = elementId.ToString("D");
            var number = versionRepository.Where(v => v.Templateworkflowid == templateId && v.Content.Contains(text))
                .OrderByDescending(v => v.Number).Select(v => (int?)v.Number).FirstOrDefault();
            return number is int n ? ProcessDesign.VersionLabel(n) : null;
        }

        public async Task<List<string>> EnsureFirstVersionsAsync()
        {
            var done = new List<string>();
            var versioned = versionRepository.Where(v => true).Select(v => v.Templateworkflowid).Distinct().ToHashSet();
            foreach (var template in (await templateRepository.GetAllAsync())
                         .Where(t => !t.Isdeleted && t.Status != TemplateStatus.OnDesign && !versioned.Contains(t.Id)))
            {
                var version = await SaveVersionAsync(template.Id);
                await ChooseAsync((await templateRepository.GetByIdAsync(template.Id))!, version, template.Status);
                done.Add(template.Name);
            }
            return done;
        }

        // Writes a process's state: the chosen version (null: none) and whether it takes new requests. At most
        // one chosen row per process is the database's rule (filtered unique index), so the old one is
        // unmarked and saved before the new one is marked; all in one transaction.
        private async Task ChooseAsync(TemplateWorkflow process, TemplateWorkflowVersion? version, TemplateStatus status)
        {
            await using var transaction = await database.BeginAsync();
            foreach (var chosen in versionRepository.Where(v => v.Templateworkflowid == process.Id && v.Isactive).ToList()
                         .Where(v => v.Id != version?.Id))
            {
                chosen.Isactive = false;
                versionRepository.Update(chosen);
            }
            await unitOfWork.SaveChangesAsync();
            if (version is not null && !version.Isactive)
            {
                version.Isactive = true;
                versionRepository.Update(version);   // read untracked
            }
            process.Status = status;
            templateRepository.Update(process);
            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        private async Task<ProcessDesign?> DesignAsync(TemplateWorkflow process, Guid versionId) =>
            await LoadAsync(versionId) is { } v ? new ProcessDesign(v.Content.ToTemplate(process), v.Version, v.Content.Pages) : null;

        private async Task<(TemplateWorkflowVersion Version, VersionContent Content)?> LoadAsync(Guid versionId)
        {
            if (loaded.TryGetValue(versionId, out var cached))
                return cached;
            if (await versionRepository.GetByIdAsync(versionId) is not { } version)
                return null;
            return loaded[versionId] = (version, parsed.Of(version));
        }
    }

    // ---- A submitted step -------------------------------------------------------------------------

    /// <summary>
    /// What a submitted step keeps (the one place that writes it): the values of the fields it showed after
    /// the handlers ran (an empty shown field is kept as null) and their search text.
    /// </summary>
    public static class StepRecord
    {
        public static void Write(WorkflowStep row, TemplateWorkflow design, PageState state, FormValues form)
        {
            var fields = SearchText.FieldsOf(design);
            var values = form.Only(fields.Where(f => f.Parentfieldid is null && state.Modes.ContainsKey(f.Id)).Select(f => f.Id));
            row.Fieldvalues = values.ToJson();
            row.Searchtext = SearchText.Of(values, fields);
        }
    }

    /// <summary>
    /// A submitted step drawn again from its request's version and its own values only: no process code
    /// ([FieldStates], [FieldDefault], commands) and no page script; every field read-only.
    /// </summary>
    public static class StepView
    {
        public static (List<PageFieldDto> Fields, PageDto Page) Of(ProcessDesign design, Guid stepId, FormValues values, IPageStore live)
        {
            var all = SearchText.FieldsOf(design.Template);
            var topLevel = all.Where(f => f.Parentfieldid is null).ToList();
            var fields = topLevel
                .Where(f => values.Get(f.Id) is not null)
                .Select(f => new PageFieldDto
                {
                    FieldId = f.Id,
                    Label = f.Label,
                    DataType = f.Datatype,
                    Mode = FieldModes.ReadOnly,
                    Value = values.Get(f.Id) is JsonElement value ? FormValues.ForScreen(f.Datatype, value) : null,
                    Columns = StepPage.Columns(design.Template, f)
                })
                .ToList();
            return (fields, StepPage.Page(design.Page(stepId, live, withScript: false), design.Template, stepId, fields));
        }
    }

    // ---- Search text ---------------------------------------------------------------------------------

    /// <summary>
    /// The text a step's values are found by, and the form a search query takes: the same function for
    /// both (a value and a query match only if they are normalized alike). From a picked record only its
    /// text, from a table every cell, dates and numbers also as Turkish users write them; booleans and
    /// ids are left out. Case folding treats I, İ, ı and i as one letter (Turkish and English text both
    /// match whatever case the user types); other accents are left to the full-text index (accent-insensitive).
    /// </summary>
    public static class SearchText
    {
        private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>The design's fields in order (columns of a Table field have Parentfieldid).</summary>
        public static List<TemplateWorkflowField> FieldsOf(TemplateWorkflow design) =>
            design.TemplateWorkflowFields.Where(f => !f.Isdeleted).OrderBy(f => f.Sortorder).ThenBy(f => f.Id).ToList();

        public static string? Of(FormValues values, IReadOnlyList<TemplateWorkflowField> fields)
        {
            var text = Normalize(Plain(values, fields));
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }

        /// <summary>The same words as people wrote them (a search result shows them).</summary>
        public static string Plain(FormValues values, IReadOnlyList<TemplateWorkflowField> fields)
        {
            var columns = fields.Where(f => f.Parentfieldid is not null).ToLookup(f => f.Parentfieldid!.Value);
            var parts = new List<string>();
            foreach (var field in fields.Where(f => f.Parentfieldid is null))
                if (values.Get(field.Id) is JsonElement value)
                    Add(parts, field, value, columns);
            return string.Join(" ", parts.Distinct());
        }

        public static string Normalize(string text) =>
            text.Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i').ToLowerInvariant().Trim();

        private static void Add(List<string> parts, TemplateWorkflowField field, JsonElement value, ILookup<Guid, TemplateWorkflowField> columns)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Null or JsonValueKind.Undefined or JsonValueKind.True or JsonValueKind.False:
                    return;
                case JsonValueKind.Number:
                    parts.Add(value.GetRawText());
                    if (value.TryGetDecimal(out var number))
                        parts.Add(number.ToString("0.##########", Turkish));
                    return;
                case JsonValueKind.String:
                    var text = value.GetString() ?? string.Empty;
                    parts.Add(text);
                    if (field.Datatype == FieldDataTypes.Date && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        parts.Add(date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
                    // A moment is found by its day too, as people write it (its UTC day).
                    else if (field.Datatype == FieldDataTypes.DateTime && FormValues.Moment(text) is { } moment)
                        parts.Add(moment.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
                    return;
                case JsonValueKind.Object when field.Datatype == FieldDataTypes.Reference:
                    if (value.TryGetProperty("text", out var shown) && shown.ValueKind == JsonValueKind.String)
                        parts.Add(shown.GetString()!);
                    return;
                case JsonValueKind.Array when field.Datatype == FieldDataTypes.Files:
                    foreach (var file in value.EnumerateArray().Where(f => f.ValueKind == JsonValueKind.Object))
                        if (file.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String)
                            parts.Add(name.GetString()!);
                    return;
                case JsonValueKind.Array when field.Datatype == FieldDataTypes.Table:
                    foreach (var row in value.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Object))
                        foreach (var column in columns[field.Id])
                            if (row.TryGetProperty(column.Id.ToString("D"), out var cell))
                                Add(parts, column, cell, columns);
                    return;
            }
        }
    }
}
